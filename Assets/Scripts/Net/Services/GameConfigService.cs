using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using WorldIsMine.Net.Protocol;

namespace WorldIsMine.Net.Services
{
    /// <summary>校验整份服务端游戏配置。校验通过前不替换上一份可用快照。</summary>
    public static class GameConfigValidator
    {
        /// <summary>检查配置版本、各表主键、数值范围、部署平台与跨表引用。</summary>
        public static void Validate(S2CGameConfigPush config, string platform)
        {
            if (string.IsNullOrWhiteSpace(config.Version) || string.IsNullOrWhiteSpace(platform))
                throw new InvalidDataException("游戏配置缺少版本或平台。");

            // 主服仅要求礼物表非空。其他表允许为空，但每个非零的跨表引用仍须找到目标。
            if (config.Gifts.Count == 0)
                throw new InvalidDataException("全量配置缺少礼物表。");
            Index(config.Gifts, g => g.Id, g => ValidItem(g.Name, g.Platform, platform, g.Cost) &&
                g.GiftValue >= 0 && ValidDelivery(g));
            Index(config.Equipments, e => e.Id, e => ValidItem(e.Name, e.Platform, platform, e.Cost));
            Index(config.Buffs, b => b.Id, b => ValidItem(b.Name, b.Platform, platform, b.Cost));
            HashSet<int> objects = Index(config.FlyObjects, f => f.Id, f => NonNegative(f.Speed));
            HashSet<int> skills = Index(config.Skills, s => s.Id, s =>
                (s.FlyObjectId == 0 || objects.Contains(s.FlyObjectId)) &&
                NonNegative(s.SearchRange) && NonNegative(s.AttackRange) && NonNegative(s.SkillArea) &&
                NonNegative(s.Cooldown));
            Index(config.Soldiers, s => s.Id, s =>
            {
                if (s.Hp <= 0 || !NonNegative(s.MoveSpeed) || !NonNegative(s.Radius))
                    return false;
                foreach (int id in s.SkillIds)
                    if (id != 0 && !skills.Contains(id))
                        return false;
                return true;
            });
        }

        /// <summary>未开放与纯展示礼物不能附带兵种。出兵礼物必须明确两侧的单位和单件数量。</summary>
        private static bool ValidDelivery(GameGiftConfig gift) => gift.TroopId == 0
            ? gift.DisplayId >= 0 && gift.TroopCount == 0 && gift.RedUnitId == 0 && gift.BlueUnitId == 0
            : gift.DisplayId > 0 && gift.TroopCount > 0 && gift.RedUnitId > 0 && gift.BlueUnitId > 0;

        /// <summary>数量由主服核定，按已校验规则复核单件乘数，禁止少发、多发或缺兵仍确认。</summary>
        public static bool MatchesDelivery(GameGiftConfig gift, int count, PlayerProtocol.GiftTroopSpawnData spawn)
        {
            if (gift == null || gift.DisplayId <= 0 || count <= 0 || !ValidDelivery(gift)) return false;
            if (gift.TroopId == 0) return spawn == null;
            return spawn != null && spawn.TroopId == gift.TroopId &&
                (long)gift.TroopCount * count == spawn.TroopCount;
        }

        /// <summary>同一张表内不允许重复主键、非正主键或无效行。</summary>
        private static HashSet<int> Index<T>(IEnumerable<T> rows, Func<T, int> id, Func<T, bool> valid)
        {
            var result = new HashSet<int>();
            foreach (T row in rows)
            {
                int key = id(row);
                if (key <= 0 || !result.Add(key) || !valid(row))
                    throw new InvalidDataException($"游戏配置 {typeof(T).Name} 存在重复或非法行，编号 {key}。");
            }
            return result;
        }

        /// <summary>禁止将其他平台的数据用于当前部署。</summary>
        private static bool ValidItem(string name, string source, string platform, float cost) =>
            !string.IsNullOrWhiteSpace(name) && string.Equals(source, platform, StringComparison.OrdinalIgnoreCase)
            && NonNegative(cost);

        /// <summary>仅接受非负有限值，兼容 Unity 运行时。</summary>
        private static bool NonNegative(float value) => value >= 0 && !float.IsInfinity(value);
    }

    /// <summary>一次新连接的配置等待器，限制提前到达的业务包，防止未校验配置时提前开局。</summary>
    internal sealed class GameConfigService
    {
        private const int MaxPackets = 64;
        private const int MaxBytes = 2 * 1024 * 1024;
        private readonly Queue<NetPacket> _deferred = new Queue<NetPacket>();
        private readonly TaskCompletionSource<Exception> _completion =
            new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _bytes;

        /// <summary>只保留待验身份，不保存票据。</summary>
        public GameConfigService(BindOptions expected)
        {
            AnchorId = expected.AnchorId;
            RoomId = expected.RoomId;
            Platform = expected.Platform;
        }

        private string AnchorId { get; }
        private string RoomId { get; }
        private string Platform { get; }

        /// <summary>确认主服回包与经平台核验的主播及房间一致。</summary>
        public bool Matches(ClientBindResponse response) =>
            response.AnchorId == AnchorId && response.RoomId == RoomId && response.Platform == Platform;

        /// <summary>等待本连接的首份有效配置，断线、超时和取消均中止等待。</summary>
        public async Task WaitAsync(TimeSpan timeout, CancellationToken token)
        {
            Exception failure = await RequestAwaiter<Exception>.WaitAsync(_completion.Task, timeout, token)
                .ConfigureAwait(false);
            if (failure != null)
                throw failure;
        }

        /// <summary>仅接收线程写入队列，超出上限时放弃本次连接并重新获取快照。</summary>
        public bool TryDefer(NetPacket packet)
        {
            if (_deferred.Count >= MaxPackets || packet.Body.Length > MaxBytes - _bytes)
                return false;
            _bytes += packet.Body.Length;
            _deferred.Enqueue(packet);
            return true;
        }

        /// <summary>收到全量配置就恢复业务分发，不让查局期间的批量补发占用配置前缓存。</summary>
        public void Flush(Action<NetPacket> dispatch)
        {
            while (_deferred.Count != 0)
                dispatch(_deferred.Dequeue());
        }

        /// <summary>只有当前绑定要求的配置和查局确认均已到达时才允许开推。</summary>
        public void Complete() => _completion.TrySetResult(null);

        /// <summary>中断本次等待。绑定失败时调用方可以直接使用拒绝结果。</summary>
        public void Fail(Exception failure) => _completion.TrySetResult(failure);
    }
}

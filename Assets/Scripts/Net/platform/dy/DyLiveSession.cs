using System;
using System.Collections;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using ByteDance.LiveOpenSdk;
using ByteDance.LiveOpenSdk.Room;
using ByteDance.LiveOpenSdk.Runtime;
using ByteDance.LiveOpenSdk.Utilities;
using UnityEngine;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Platform.Dy
{
    /// <summary>PC 直播伴侣入口。SDK、推送和游戏长连接分别维护生命周期，所有状态切换都在主线程。</summary>
    public sealed class DyLiveSession : MonoBehaviour
    {
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private NetworkRuntime _runtime;
        private ILiveOpenSdk _sdk;
        private IRoomInfoService _rooms;
        private DyPushService _push;
        private IPlatformLogin _login;
        private PlatformSession _session;
        private string _roomId;
        private bool _quitting;
        private bool _released;
        private bool _roomChanged;
        private Task<bool> _releaseLogout;
        private float _nextGiftCheck;
        private Task _giftCheck;

        /// <summary>在场景 Awake 后复用已有网络入口，未挂载的项目创建一份常驻网络实例。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (!LivePlatform.Required) return;
            NetworkRuntime runtime = NetworkRuntime.Instance;
            if (runtime == null)
            {
                var host = new GameObject("LiveNetwork");
                DontDestroyOnLoad(host);
                runtime = host.AddComponent<NetworkRuntime>();
            }
            if (runtime.GetComponent<DyLiveSession>() == null)
                runtime.gameObject.AddComponent<DyLiveSession>();
        }

        /// <summary>SDK 在主线程初始化一次；凭据来自直播伴侣，正式包不回落到编辑器身份。</summary>
        private async void Start()
        {
            _runtime = GetComponent<NetworkRuntime>();
            _runtime.SessionTerminated += OnTerminated;
            Application.wantsToQuit += OnWantsToQuit;
            CancellationToken token = _lifetime.Token;
            try
            {
                string appId = ReadAppId();
                if (_runtime.TestMode || _runtime.TransportMode != Config.NetworkTransportMode.WebSocket)
                    throw new LoginDeniedException("invalid_platform_endpoint");
                _login = new DyLoginService(_runtime.WebSocketUrl);
                _sdk = LiveOpenSdk.Instance;
                _sdk.DefaultSynchronizationContext = SynchronizationContext.Current;
                _sdk.Initialize(appId);
                if (string.IsNullOrWhiteSpace(_sdk.Env.Token))
                    throw new LoginDeniedException("missing_launch_token");
                _rooms = _sdk.GetRoomInfoService();
                var waiting = _rooms.WaitForRoomInfoAsync();
                if (await Task.WhenAny(waiting, Task.Delay(25000, token)) != waiting)
                    throw new LoginDeniedException("missing_room");
                token.ThrowIfCancellationRequested();
                _roomId = (await waiting)?.RoomId;
                if (string.IsNullOrWhiteSpace(_roomId)) throw new LoginDeniedException("missing_room");
                _rooms.OnRoomInfoChanged += OnRoomChanged;
                _push = new DyPushService(_sdk, OnPushDisconnected,
                    () => _runtime.Client.Player.LocalRounds.AcceptsSdkGift);
                _runtime.GiftConfirmed += _push.ConfirmGift;
                _runtime.GiftRejected += _push.RejectGift;
                StartCoroutine(AfterRender());
                await RunAsync(token);
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            catch (LoginDeniedException denied) { Terminate(Describe(denied.Message)); }
            catch (InvalidDataException) { Terminate("游戏配置校验失败，请检查版本后重启。", releaseOnly: true); }
            catch (Exception) { Terminate("直播服务初始化失败，请从直播伴侣重新启动。", releaseOnly: true); }
        }

        /// <summary>只读取公开的玩法 AppId。调试环境可用环境变量覆盖项目资源。</summary>
        private static string ReadAppId()
        {
            string appId = Resources.Load<TextAsset>("SKBZ_DyAppId")?.text?.Trim();
            if (Debug.isDebugBuild)
                appId = Environment.GetEnvironmentVariable("SKBZ_DY_APP_ID")?.Trim() ?? appId;
            if (string.IsNullOrEmpty(appId) || !appId.StartsWith("tt", StringComparison.Ordinal) ||
                appId.Length < 5 || appId.Length > 64)
                throw new LoginDeniedException("missing_app_id");
            return appId;
        }

        /// <summary>单个循环串行处理首登及游戏服重连。SDK 断开只暂停开局，不重复发登录请求。</summary>
        private async Task RunAsync(CancellationToken token)
        {
            int delay = 1;
            while (!token.IsCancellationRequested)
            {
                if (SessionEnded()) return;
                try
                {
                    bool reconnect = _session != null;
                    SetReady(false, reconnect ? "正在恢复游戏连接…" : "正在验证直播间…");
                    var next = reconnect
                        ? await _login.RefreshAsync(_session, token)
                        : await _login.LoginAsync(_sdk.Env.Token, _roomId, token);
                    // 首登响应和换房事件可能在同一帧到达，迟到的旧房凭据也必须注销。
                    if (_roomChanged && !reconnect && !_released)
                    {
                        _releaseLogout = RequestLogoutAsync(next, releaseOnly: true);
                        return;
                    }
                    token.ThrowIfCancellationRequested();
                    if (SessionEnded()) return;
                    _session = next;
                    var result = await _runtime.StartAnchorSessionAsync(next.anchorId, next.anchorName,
                        next.roomId, next.authTicket, token, next.platform);
                    token.ThrowIfCancellationRequested();
                    if (!result.Success && !CanRetryBind(result.Reason))
                        throw new LoginDeniedException(result.Reason);

                    if (result.Success) delay = 1;
                    var checks = new DyGiftChecks();
                    float? waitingSince = null;
                    while (result.Success && _runtime.ReadyForPlatformPush &&
                           _runtime.Client.State == TransportState.Connected)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!_runtime.TryValidateLiveGifts())
                        {
                            if (SessionEnded()) return;
                            waitingSince ??= Time.unscaledTime;
                            if (Time.unscaledTime - waitingSince.Value >= 10)
                                throw new InvalidDataException("战斗适配器未就绪。");
                            SetReady(false, "正在等待战斗场景…");
                            await Task.Delay(100, token);
                            continue;
                        }
                        waitingSince = null;
                        _push.EnsureStarted(token);
                        SetReady(_push.Ready, _push.Ready ? checks.Status : "正在连接直播互动…");
                        if (!checks.LimitReached && Time.unscaledTime >= _nextGiftCheck &&
                            (_giftCheck == null || _giftCheck.IsCompleted))
                        {
                            _nextGiftCheck = Time.unscaledTime + 1;
                            string[] ids = _push.TakeDueGiftChecks(next, out var counts);
                            if (ids.Length > 0) _giftCheck = CheckGiftsAsync(next, checks, ids, counts, token);
                        }
                        await Task.Delay(100, token);
                    }
                }
                catch (Exception ex) when (!token.IsCancellationRequested && IsTemporary(ex))
                {
                    // 暂时断线不退出 SDK，也不清除待主服确认的礼物。
                }

                token.ThrowIfCancellationRequested();
                if (SessionEnded()) return;
                SetReady(false, "连接暂时中断，正在重试…");
                await _runtime.StopClientAsync();
                await Task.Delay(delay * 1000, token);
                delay = Math.Min(delay * 2, 8);
            }
        }

        /// <summary>只为短票到期、房间正在清理或临时绑定失败换票。身份冲突和撤权必须终止。</summary>
        public static bool CanRetryBind(string reason) => NetworkRuntime.CanRetryBind(reason);

        /// <summary>接收线程可能已收到撤权包，但主线程事件仍在排队。换票、展示和履约前直接核实。</summary>
        private bool SessionEnded()
        {
            if (_lifetime.IsCancellationRequested) return true;
            var last = _runtime?.LastStartResult;
            if (last?.TerminationMessage == null) return false;
            OnTerminated(last);
            return true;
        }

        /// <summary>SDK 断开只暂停开局，不中断主服连接或本场礼物记录。</summary>
        private void OnPushDisconnected()
        {
            if (!_lifetime.IsCancellationRequested && _runtime.ReadyForPlatformPush)
                SetReady(false, "正在恢复直播互动…");
        }

        /// <summary>以当前连接身份核实已展示礼物，换票、撤权或断线后丢弃过期响应。</summary>
        private async Task CheckGiftsAsync(PlatformSession session, DyGiftChecks checks, string[] ids, int[] counts,
            CancellationToken token)
        {
            string[] applied = null;
            try
            {
                string[] result = await _login.GetAppliedGiftsAsync(session, ids, counts, token);
                applied = checks.Accept(result, Current());
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            catch (Exception) { Debug.LogWarning("[DY] 暂未取得礼物处理结果，稍后重试。"); }
            finally
            {
                // 同场换票或断线仅释放在途标记，不把旧票响应计作成功查询。
                if (!token.IsCancellationRequested) _push.CompleteGiftChecks(ids, applied);
            }

            bool Current() => !token.IsCancellationRequested && _session == session &&
                _runtime.ReadyForPlatformPush && _runtime.Client.State == TransportState.Connected && !SessionEnded();
        }

        /// <summary>仅对网络、超时和对端断流进行退避重试。</summary>
        private static bool IsTemporary(Exception exception) =>
            !(exception is InvalidDataException) &&
            (exception is HttpRequestException || exception is IOException || exception is WebSocketException ||
             exception is System.Net.Sockets.SocketException ||
             exception is TimeoutException || exception is OperationCanceledException);

        /// <summary>将主服会话和直播互动的就绪状态同步给游戏操作入口。</summary>
        private void SetReady(bool value, string status)
        {
            _runtime.SetPlatformReady(value);
            LivePlatform.SetStatus(value && _runtime.IsAnchorSessionReady, status);
        }

        /// <summary>在原场次失去有效性时停止旧绑定，不复用其他房间的凭据。</summary>
        private void OnRoomChanged(IRoomInfo room)
        {
            if (_roomChanged || room?.RoomId == _roomId) return;
            _roomChanged = true;
            Terminate("直播间已变更，请从直播伴侣重新启动。", releaseOnly: true);
        }

        /// <summary>顶号、封禁、踢线和撤销票据均为终止指令。</summary>
        private void OnTerminated(AnchorSessionStartResult result) =>
            Terminate(result.TerminationMessage ?? Describe(result.Reason));

        /// <summary>将服务端错误码映射为操作提示，不显示平台返回的原始内容。</summary>
        private static string Describe(string code) => code switch
        {
            "missing_app_id" => "未配置抖音玩法 AppId，请检查客户端配置。",
            "account_banned" => "主播账号已被封禁。",
            "session_replaced" => "当前直播间已由其他连接接管。",
            "session_kicked" => "当前连接已被管理员断开。",
            "room_occupied" or "room_owned_by_other_anchor" => "直播间已被其他主播占用。",
            "anchor_in_other_room" => "该主播有另一场直播尚未结束，请先退出原房间。",
            "refresh_expired" or "auth_ticket_revoked" => "登录已过期，请从直播伴侣重新启动。",
            "invalid_platform_endpoint" => "直播登录需要安全的游戏服务地址。",
            _ => "无法验证本场直播身份，请从直播伴侣重新启动。"
        };

        /// <summary>换房或本地校验失败只释放原场凭据。顶号和撤权只清理本地，绝不申请房间级停推。</summary>
        private void Terminate(string status, bool releaseOnly = false)
        {
            if (_lifetime.IsCancellationRequested) return;
            PlatformSession previous = _session;
            SetReady(false, status);
            Debug.LogWarning("[DY] " + status);
            _lifetime.Cancel();
            Detach();
            _session = null;
            if (releaseOnly && previous != null && !_quitting && _runtime.LastStartResult?.TerminationMessage == null)
                _releaseLogout = RequestLogoutAsync(previous, releaseOnly: true);
            _ = _runtime.StopClientAsync();
        }

        /// <summary>只在主界面可见时把队列交给游戏层渲染。</summary>
        private void LateUpdate()
        {
            if (!SessionEnded()) _push?.PresentFrame();
        }

        /// <summary>实际绘制完毕后再报告履约。SDK 先行展示的礼物还需主服确认。</summary>
        private IEnumerator AfterRender()
        {
            var end = new WaitForEndOfFrame();
            while (!_lifetime.IsCancellationRequested)
            {
                yield return end;
                if (!SessionEnded()) _push.AfterRender();
            }
        }

        /// <summary>退出程序时保留短暂清理窗口，网络超时不能阻塞主播关播。</summary>
        private bool OnWantsToQuit()
        {
            if (_released || (_session == null && (_releaseLogout == null || _releaseLogout.IsCompleted))) return true;
            if (!_quitting)
            {
                _quitting = true;
                _ = ExitAsync();
            }
            return false;
        }

        /// <summary>独立于已取消的游戏连接注销旧凭据。超时、切房或未获授权时禁止发送 SDK 停推指令。</summary>
        private async Task<bool> RequestLogoutAsync(PlatformSession session, bool releaseOnly)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                var logout = _login.LogoutAsync(session, timeout.Token, releaseOnly);
                if (await Task.WhenAny(logout, Task.Delay(Timeout.Infinite, timeout.Token)) == logout)
                    return await logout && !timeout.IsCancellationRequested && !releaseOnly;
                // 超时后的网络错误只作观察，迟到响应不能用于停推。
                _ = logout.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            }
            catch (Exception) { }
            Debug.LogWarning("[DY] 未完成原直播间游戏会话的注销确认。");
            return false;
        }

        /// <summary>主服确认当前会话所有权后才结束本场任务，未确认时只移除本地监听。</summary>
        private async Task ExitAsync()
        {
            SetReady(false, "正在结束直播互动…");
            _lifetime.Cancel();
            Detach();
            try
            {
                // 主服只为获准停推的旧端保留五秒。超时或切房后丢弃迟到授权，避免误停新端。
                if (await (_releaseLogout ?? RequestLogoutAsync(_session, releaseOnly: false)) &&
                    !_released && !_roomChanged)
                {
                    using var stopping = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                    Task stop = _push.StopGrantedTasksAsync(stopping.Token, () => !_released && !_roomChanged &&
                        _session?.roomId == _roomId && _rooms?.RoomInfo?.RoomId == _roomId);
                    if (await Task.WhenAny(stop, Task.Delay(1500)) == stop) await stop;
                    else stopping.Cancel();
                }
            }
            catch (Exception) { Debug.LogWarning("[DY] 未完成远端停推确认，正在关闭本地连接。"); }
            finally
            {
                Release();
                Application.Quit();
            }
        }

        /// <summary>解除本地 SDK 和主服订阅。清理流程允许重复调用。</summary>
        private void Detach()
        {
            if (_rooms != null && (!_quitting || _released)) _rooms.OnRoomInfoChanged -= OnRoomChanged;
            if (_runtime != null)
            {
                _runtime.SessionTerminated -= OnTerminated;
                if (_push != null)
                {
                    _runtime.GiftConfirmed -= _push.ConfirmGift;
                    _runtime.GiftRejected -= _push.RejectGift;
                }
            }
            _push?.Dispose();
        }

        /// <summary>进程被系统关闭或场景组件被销毁时无需等待网络响应。</summary>
        private void OnDestroy() => Release();

        /// <summary>释放 SDK 与本场的临时凭据。</summary>
        private void Release()
        {
            if (_released) return;
            _released = true;
            LivePlatform.SetStatus(false, LivePlatform.Status);
            Application.wantsToQuit -= OnWantsToQuit;
            _lifetime.Cancel();
            Detach();
            _session = null;
            _login?.Dispose();
            _lifetime.Dispose();
            try { _sdk?.Uninitialize(); }
            catch (Exception) { Debug.LogWarning("[DY] SDK 释放失败。"); }
        }
    }
}

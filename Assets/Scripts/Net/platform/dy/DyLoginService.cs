using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace WorldIsMine.Net.Platform.Dy
{
    /// <summary>只传递受控错误码，避免在 Unity 日志中输出任何平台请求或凭据。</summary>
    internal sealed class LoginDeniedException : Exception
    {
        /// <summary>保存需要停止自动重试的登录失败原因。</summary>
        internal LoginDeniedException(string reason) : base(reason) { }
    }

    /// <summary>每次绑定独立维护补查时限。只读接口到期不撤销游戏连接和 SDK 履约资格。</summary>
    public sealed class DyGiftChecks
    {
        public bool LimitReached { get; private set; }
        public string Status => LimitReached ? "在线已满 24 小时，礼物补查已停止。请在本局结束后从直播伴侣重新启动。" : "";

        /// <summary>只处理当前连接的有效应答。到期不算作一次空结果，也不影响已排队的回执。</summary>
        public string[] Accept(string[] applied, bool current)
        {
            if (!current) return null;
            if (applied == null) LimitReached = true;
            return applied;
        }
    }

    /// <summary>向同一游戏网关换取仅本房间有效的游戏票据，绝不在客户端持有应用密钥。</summary>
    public sealed class DyLoginService : IPlatformLogin
    {
        /// <summary>直播伴侣传入的临时凭据和 SDK 上报的房间号，仅用于首次核验。</summary>
        [Serializable] private sealed class LoginRequest { public string startupToken; public string roomId; }
        /// <summary>本场续登时向主服提供的会话凭据。</summary>
        [Serializable] private sealed class SessionRequest { public string refreshToken; }
        /// <summary>换房时只注销原游戏会话，避免获得新房间的停推权限。</summary>
        [Serializable] private sealed class LogoutRequest { public string refreshToken; public bool releaseOnly; }
        /// <summary>只传递当前凭据和待确认的原始礼物编号。</summary>
        [Serializable] private sealed class GiftQuery
        {
            public string refreshToken;
            public string[] messageIds;
            public int[] displayedCounts;
        }
        private const int MaxGiftQueryBytes = 8192;
        /// <summary>主服已确认处理的礼物编号。</summary>
        [Serializable] private sealed class GiftResult { public string[] applied = null; }
        /// <summary>游戏登录服务的错误回应。</summary>
        [Serializable] private sealed class Failure { public string error = ""; }

        private readonly HttpClient _http;

        /// <summary>只从当前 WSS 地址派生 HTTPS 网关，拒绝带身份字段的地址和跳转。</summary>
        public DyLoginService(string webSocketUrl)
        {
            _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            {
                BaseAddress = GetGateway(webSocketUrl),
                Timeout = TimeSpan.FromSeconds(12),
                MaxResponseContentBufferSize = 65536
            };
        }

        /// <summary>从可信传输配置中提取主机和端口，登录凭据不会进入 URL。</summary>
        public static Uri GetGateway(string webSocketUrl)
        {
            if (!Uri.TryCreate(webSocketUrl, UriKind.Absolute, out var endpoint) ||
                endpoint.Scheme != "wss" || endpoint.UserInfo.Length != 0 ||
                endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0)
                throw new InvalidDataException("invalid_platform_endpoint");

            return new UriBuilder(Uri.UriSchemeHttps, endpoint.Host, endpoint.Port).Uri;
        }

        /// <summary>启动凭据只发送给后端核验服务，不接受客户端声明的主播编号。</summary>
        public async Task<PlatformSession> LoginAsync(string startupToken, string roomId, CancellationToken cancellation)
        {
            if (string.IsNullOrWhiteSpace(startupToken) || string.IsNullOrWhiteSpace(roomId))
                throw new LoginDeniedException("missing_launch_token");
            var request = new LoginRequest { startupToken = startupToken, roomId = roomId };
            var result = await PostAsync("/api/auth/douyin", request, cancellation);
            return Validate(result, roomId);
        }

        /// <summary>刷新时拒绝主播、房间或平台发生变化。</summary>
        public async Task<PlatformSession> RefreshAsync(PlatformSession current, CancellationToken cancellation)
        {
            var request = new SessionRequest { refreshToken = current.refreshToken };
            var result = await PostAsync("/api/auth/refresh", request, cancellation);
            var session = Validate(result, current.roomId);
            if (session.anchorId != current.anchorId) throw new LoginDeniedException("identity_changed");
            return session;
        }

        /// <summary>以实际 JSON 转义后的 UTF-8 长度为准。分批不额外发请求，每秒仍然至多一批。</summary>
        public static int FitGiftQuery(string token, string[] ids, int[] counts)
        {
            if (ids.Length is < 1 or > 32 || counts.Length != ids.Length)
                throw new ArgumentException("礼物补查编号与数量不匹配。");
            while (true)
            {
                var request = new GiftQuery { refreshToken = token, messageIds = ids, displayedCounts = counts };
                if (Encoding.UTF8.GetByteCount(JsonUtility.ToJson(request)) <= MaxGiftQueryBytes) return ids.Length;
                if (ids.Length == 1) throw new InvalidDataException("礼物补查请求超出限制。");
                int limit = ids.Length / 2;
                Array.Resize(ref ids, limit);
                Array.Resize(ref counts, limit);
            }
        }

        /// <summary>补查断线时落下的确认。只有当前在线凭据达到时限才提示重开。</summary>
        public async Task<string[]> GetAppliedGiftsAsync(PlatformSession current, string[] messageIds,
            int[] displayedCounts, CancellationToken cancellation)
        {
            using var body = Encode(new GiftQuery
            {
                refreshToken = current.refreshToken, messageIds = messageIds, displayedCounts = displayedCounts
            });
            using var response = await _http.PostAsync("/api/auth/gift-status", body, cancellation);
            string json = await response.Content.ReadAsStringAsync();
            return ReadGiftResult(response.StatusCode, json);
        }

        /// <summary>只有明确到期才返回 null。有效空数组表示未入账，服务异常或缺少字段需重查。</summary>
        public static string[] ReadGiftResult(HttpStatusCode statusCode, string json)
        {
            if (statusCode == HttpStatusCode.Unauthorized &&
                JsonUtility.FromJson<Failure>(json)?.error == "session_limit_reached")
                return null;
            if (statusCode != HttpStatusCode.OK) throw new HttpRequestException("gift_status_unavailable");
            return JsonUtility.FromJson<GiftResult>(json)?.applied ??
                throw new InvalidDataException("invalid_gift_status");
        }

        /// <summary>仅在后端确认自己仍是当前持有人后才允许结束房间级别的推送。</summary>
        public async Task<bool> LogoutAsync(PlatformSession current, CancellationToken cancellation, bool releaseOnly = false)
        {
            using var body = Encode(new LogoutRequest { refreshToken = current.refreshToken, releaseOnly = releaseOnly });
            using var response = await _http.PostAsync("/api/auth/logout", body, cancellation);
            if (releaseOnly && response.StatusCode != HttpStatusCode.Unauthorized)
                response.EnsureSuccessStatusCode();
            return !releaseOnly && response.StatusCode == HttpStatusCode.NoContent;
        }

        /// <summary>将凭据仅放在请求正文中。</summary>
        private static StringContent Encode(object request) =>
            new StringContent(JsonUtility.ToJson(request), Encoding.UTF8, "application/json");

        /// <summary>只重试故障、限流和超时，拒绝身份或会话时不循环申请新票。</summary>
        private async Task<PlatformSession> PostAsync(string path, object request, CancellationToken cancellation)
        {
            using var body = Encode(request);
            using var response = await _http.PostAsync(path, body, cancellation);
            int status = (int)response.StatusCode;
            if (status == 408 || status == 429 || status >= 500)
                throw new HttpRequestException("platform_unavailable");

            string json = await response.Content.ReadAsStringAsync();
            if (status != 200)
            {
                string reason;
                try { reason = JsonUtility.FromJson<Failure>(json)?.error; }
                catch (ArgumentException) { reason = null; }
                throw new LoginDeniedException(reason ?? "login_rejected");
            }
            return JsonUtility.FromJson<PlatformSession>(json);
        }

        /// <summary>检查返回字段完整性，保持房间编号的字符串精度。</summary>
        private static PlatformSession Validate(PlatformSession session, string roomId)
        {
            if (session == null || session.platform != "dy" || session.roomId != roomId ||
                string.IsNullOrWhiteSpace(session.anchorId) || string.IsNullOrWhiteSpace(session.authTicket) ||
                string.IsNullOrWhiteSpace(session.refreshToken))
                throw new LoginDeniedException("invalid_login_response");
            return session;
        }

        /// <summary>销毁网络资源并取消未完成的登录调用。</summary>
        public void Dispose() => _http.Dispose();
    }
}

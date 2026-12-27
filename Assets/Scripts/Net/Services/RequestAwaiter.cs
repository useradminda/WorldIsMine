using System;
using System.Threading;
using System.Threading.Tasks;

namespace WorldIsMine.Net.Services
{
    internal sealed class RequestAwaiter<T>
    {
        private readonly object _gate = new object();
        private TaskCompletionSource<T> _pending;

        public bool IsPending
        {
            get
            {
                lock (_gate)
                    return _pending != null && !_pending.Task.IsCompleted;
            }
        }

        public TaskCompletionSource<T> Begin()
        {
            lock (_gate)
            {
                if (_pending != null)
                    throw new InvalidOperationException($"A {typeof(T).Name} request is already pending.");

                _pending = new TaskCompletionSource<T>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                return _pending;
            }
        }

        public void Complete(T value)
        {
            TaskCompletionSource<T> pending;
            lock (_gate)
                pending = _pending;
            pending?.TrySetResult(value);
        }

        public void Fail(Exception exception)
        {
            TaskCompletionSource<T> pending;
            lock (_gate)
                pending = _pending;
            pending?.TrySetException(exception);
        }

        public void End(TaskCompletionSource<T> owner)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_pending, owner))
                    _pending = null;
            }
        }

        /// <summary>发包和回包共用截止时间。底层写入阻塞或忽略取消时，调用方仍能关闭当前连接。</summary>
        public static async Task<T> WaitAsync(Task<T> response, TimeSpan timeout, CancellationToken cancellationToken,
            Func<CancellationToken, Task> send = null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Task deadline = Task.Delay(timeout, lifetime.Token);
            try
            {
                Task writing = send == null ? Task.CompletedTask : send(lifetime.Token);
                if (await Task.WhenAny(writing, deadline).ConfigureAwait(false) != writing)
                {
                    // 关闭连接可能让尚未结束的写入在稍后失败，观察该异常以免泄漏。
                    _ = writing.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    cancellationToken.ThrowIfCancellationRequested();
                    throw new TimeoutException($"发送 {typeof(T).Name} 请求超时。");
                }
                await writing.ConfigureAwait(false);
                if (await Task.WhenAny(response, deadline).ConfigureAwait(false) == response)
                    return await response.ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException($"等待 {typeof(T).Name} 响应超时。");
            }
            finally
            {
                lifetime.Cancel();
            }
        }
    }
}

namespace Test.Shared
{
    using System;
    using System.Collections.Concurrent;
    using System.Net.WebSockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A minimal browser-or-mobile WebSocket client for relay and events tests.
    /// </summary>
    public sealed class WsClient : IAsyncDisposable
    {
        #region Public-Members

        /// <summary>
        /// Messages received.
        /// </summary>
        public ConcurrentQueue<string> Messages { get; } = new ConcurrentQueue<string>();

        /// <summary>
        /// Close code, once closed.
        /// </summary>
        public int? CloseCode { get; private set; } = null;

        #endregion

        #region Private-Members

        private static readonly TimeSpan _CloseTimeout = TimeSpan.FromSeconds(5);
        private readonly ClientWebSocket _Socket = new ClientWebSocket();
        private readonly CancellationTokenSource _Lifetime = new CancellationTokenSource();
        private readonly TaskCompletionSource _Closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Connect.
        /// </summary>
        /// <param name="uri">ws:// URI.</param>
        /// <param name="origin">Origin header, or null.</param>
        /// <param name="cookie">Cookie header, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task ConnectAsync(string uri, string? origin, string? cookie, CancellationToken token)
        {
            if (origin != null) _Socket.Options.SetRequestHeader("Origin", origin);
            if (cookie != null) _Socket.Options.SetRequestHeader("Cookie", cookie);
            await _Socket.ConnectAsync(new Uri(uri), token).ConfigureAwait(false);
            _ = Task.Run(() => ReceiveAsync(_Lifetime.Token), CancellationToken.None);
        }

        /// <summary>
        /// Send text.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="token">Cancellation token; canceling it during the send aborts the socket.</param>
        /// <returns>Task.</returns>
        public Task SendAsync(string text, CancellationToken token = default)
        {
            return _Socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, token);
        }

        /// <summary>
        /// Wait for a message containing a substring.
        /// </summary>
        /// <param name="contains">Substring.</param>
        /// <param name="timeout">Timeout.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The message, or null.</returns>
        /// <exception cref="OperationCanceledException">The token was canceled.</exception>
        public async Task<string?> WaitForAsync(string contains, TimeSpan timeout, CancellationToken token = default)
        {
            DateTime until = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < until)
            {
                foreach (string m in Messages)
                {
                    if (m.Contains(contains, StringComparison.Ordinal)) return m;
                }

                await Task.Delay(20, token).ConfigureAwait(false);
            }

            return null;
        }

        /// <summary>
        /// Wait for the close.
        /// </summary>
        /// <param name="timeout">Timeout.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Close code or null.</returns>
        /// <exception cref="OperationCanceledException">The token was canceled.</exception>
        public async Task<int?> WaitClosedAsync(TimeSpan timeout, CancellationToken token = default)
        {
            await Task.WhenAny(_Closed.Task, Task.Delay(timeout, token)).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return CloseCode;
        }

        /// <summary>
        /// Close.
        /// </summary>
        /// <returns>Task.</returns>
        public async ValueTask DisposeAsync()
        {
            try
            {
                using (CancellationTokenSource closing = new CancellationTokenSource(_CloseTimeout))
                {
                    if (_Socket.State == WebSocketState.Open) await _Socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", closing.Token).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
            }

            _Lifetime.Cancel();
            _Socket.Dispose();
        }

        #endregion

        #region Private-Methods

        private async Task AcknowledgeCloseAsync(CancellationToken token)
        {
            try
            {
                if (_Socket.State == WebSocketState.CloseReceived) await _Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "ack", token).ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }

        private async Task ReceiveAsync(CancellationToken token)
        {
            byte[] buffer = new byte[64 * 1024];
            try
            {
                while (_Socket.State == WebSocketState.Open)
                {
                    StringBuilder text = new StringBuilder();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _Socket.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                        if (result.MessageType == WebSocketMessageType.Close) break;
                        text.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    }
                    while (!result.EndOfMessage);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await AcknowledgeCloseAsync(token).ConfigureAwait(false);
                        break;
                    }

                    Messages.Enqueue(text.ToString());
                }
            }
            catch (Exception)
            {
            }

            CloseCode = _Socket.CloseStatus.HasValue ? (int)_Socket.CloseStatus.Value : 1006;
            _Closed.TrySetResult();
        }

        #endregion
    }
}

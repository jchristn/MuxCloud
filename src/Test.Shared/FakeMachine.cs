namespace Test.Shared
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Net.WebSockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Protocol;

    /// <summary>
    /// A scripted machine that speaks the tunnel protocol with MuxCloud.Protocol, for end-to-end relay tests.
    /// </summary>
    public sealed class FakeMachine : IAsyncDisposable
    {
        #region Public-Members

        /// <summary>
        /// Machine identifier.
        /// </summary>
        public string MachineId { get; }

        /// <summary>
        /// Machine secret.
        /// </summary>
        public string Secret { get; set; }

        /// <summary>
        /// Answer relayed requests; the default echoes the path as JSON.
        /// </summary>
        public Func<HttpRequestPayload, FakeResponse> Respond { get; set; }

        /// <summary>
        /// Whether to answer pings.
        /// </summary>
        public bool AnswerPings { get; set; } = true;

        /// <summary>
        /// Whether to accept ws.open.
        /// </summary>
        public bool AcceptChannels { get; set; } = true;

        /// <summary>
        /// Requests received.
        /// </summary>
        public ConcurrentQueue<HttpRequestPayload> Requests { get; } = new ConcurrentQueue<HttpRequestPayload>();

        /// <summary>
        /// Stream identifiers that were cancelled.
        /// </summary>
        public ConcurrentQueue<string> Cancelled { get; } = new ConcurrentQueue<string>();

        /// <summary>
        /// Channel frames received, as "channelId|text".
        /// </summary>
        public ConcurrentQueue<string> ChannelFrames { get; } = new ConcurrentQueue<string>();

        /// <summary>
        /// Channels opened by the cloud.
        /// </summary>
        public ConcurrentQueue<string> OpenedChannels { get; } = new ConcurrentQueue<string>();

        /// <summary>
        /// The welcome, once received.
        /// </summary>
        public TunnelWelcomePayload? Welcome { get; private set; } = null;

        /// <summary>
        /// Close code the server sent, once closed.
        /// </summary>
        public int? CloseCode { get; private set; } = null;

        /// <summary>
        /// Close reason the server sent, once closed; null before the close.
        /// </summary>
        public string? CloseReason { get; private set; } = null;

        /// <summary>
        /// Tunnel path to connect to; null (the default) uses <see cref="TunnelProtocol.TunnelPath"/>.
        /// </summary>
        public string? TunnelPath { get; set; } = null;

        /// <summary>
        /// Completes when the socket closes.
        /// </summary>
        public Task Closed
        {
            get { return _Closed.Task; }
        }

        #endregion

        #region Private-Members

        private static readonly TimeSpan _CloseTimeout = TimeSpan.FromSeconds(5);
        private readonly string _BaseUrl;
        private readonly ClientWebSocket _Socket = new ClientWebSocket();
        private readonly SemaphoreSlim _SendLock = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _Lifetime = new CancellationTokenSource();
        private readonly TaskCompletionSource _Closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ConcurrentDictionary<string, CancellationTokenSource> _Streams = new ConcurrentDictionary<string, CancellationTokenSource>();

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="baseUrl">Cloud base URL.</param>
        /// <param name="machineId">Machine identifier.</param>
        /// <param name="secret">Machine secret.</param>
        public FakeMachine(string baseUrl, string machineId, string secret)
        {
            _BaseUrl = baseUrl;
            MachineId = machineId;
            Secret = secret;
            Respond = (HttpRequestPayload r) => new FakeResponse { Chunks = new List<string> { "{\"path\":\"" + r.Path + "\",\"method\":\"" + r.Method + "\"}" } };
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Connect and send the hello. Does not wait for the welcome.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <param name="mutate">Optional change to the hello before sending.</param>
        /// <param name="firstFrame">Optional raw first frame instead of a hello.</param>
        /// <returns>Task.</returns>
        public async Task ConnectAsync(CancellationToken token, Action<TunnelHelloPayload>? mutate = null, string? firstFrame = null)
        {
            Uri uri = TunnelProtocol.ToTunnelUri(_BaseUrl);
            if (TunnelPath != null) uri = new UriBuilder(uri) { Path = TunnelPath }.Uri;
            await _Socket.ConnectAsync(uri, token).ConfigureAwait(false);
            string ts = TunnelProof.FormatTimestamp(DateTime.UtcNow);
            string nonce = TunnelProof.CreateNonce();
            TunnelHelloPayload hello = new TunnelHelloPayload
            {
                MachineId = MachineId,
                MuxVersion = "2.0.0-test",
                MachineName = "fake",
                Hostname = "fake.local",
                Os = "TestOS",
                Capabilities = new List<string>(TunnelCapabilities.All),
                TimestampUtc = ts,
                Nonce = nonce,
                Proof = TunnelProof.ComputeProof(Secret, MachineId, ts, nonce)
            };
            mutate?.Invoke(hello);
            await SendRawAsync(firstFrame ?? TunnelProtocol.Serialize(TunnelProtocol.CreateHello(hello)), token).ConfigureAwait(false);
            _ = Task.Run(() => ReceiveLoopAsync(_Lifetime.Token), CancellationToken.None);
        }

        /// <summary>
        /// Wait for the welcome or a close.
        /// </summary>
        /// <param name="timeout">Timeout.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when welcomed.</returns>
        /// <exception cref="OperationCanceledException">The token was canceled.</exception>
        public async Task<bool> WaitWelcomeAsync(TimeSpan timeout, CancellationToken token = default)
        {
            DateTime until = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < until)
            {
                if (Welcome != null) return true;
                if (_Closed.Task.IsCompleted) return false;
                await Task.Delay(20, token).ConfigureAwait(false);
            }

            return Welcome != null;
        }

        /// <summary>
        /// Wait for the close.
        /// </summary>
        /// <param name="timeout">Timeout.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Close code, or null on timeout.</returns>
        /// <exception cref="OperationCanceledException">The token was canceled.</exception>
        public async Task<int?> WaitClosedAsync(TimeSpan timeout, CancellationToken token = default)
        {
            await Task.WhenAny(_Closed.Task, Task.Delay(timeout, token)).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return CloseCode;
        }

        /// <summary>
        /// Send a frame on a relayed channel.
        /// </summary>
        /// <param name="channelId">Channel.</param>
        /// <param name="text">Text.</param>
        /// <param name="token">Cancellation token; canceling it during a send aborts the socket.</param>
        /// <returns>Task.</returns>
        public Task PushAsync(string channelId, string text, CancellationToken token = default)
        {
            return SendAsync(TunnelProtocol.CreateWsFrame(channelId, text), token);
        }

        /// <summary>
        /// Send a status push.
        /// </summary>
        /// <param name="status">Status.</param>
        /// <param name="token">Cancellation token; canceling it during a send aborts the socket.</param>
        /// <returns>Task.</returns>
        public Task SendStatusAsync(MachineStatusPayload status, CancellationToken token = default)
        {
            return SendAsync(TunnelProtocol.CreateMachineStatus(status), token);
        }

        /// <summary>
        /// Close the socket.
        /// </summary>
        /// <returns>Task.</returns>
        public async ValueTask DisposeAsync()
        {
            _Lifetime.Cancel();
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

        private async Task ReceiveLoopAsync(CancellationToken token)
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

                    Handle(TunnelProtocol.Deserialize(text.ToString()));
                }
            }
            catch (Exception)
            {
            }

            CloseCode = _Socket.CloseStatus.HasValue ? (int)_Socket.CloseStatus.Value : 1006;
            CloseReason = _Socket.CloseStatusDescription ?? String.Empty;
            _Closed.TrySetResult();
        }

        private void Handle(TunnelEnvelope e)
        {
            switch (e.Type)
            {
                case TunnelMessageTypes.Welcome:
                    Welcome = e.Welcome;
                    break;
                case TunnelMessageTypes.Ping:
                    if (AnswerPings) _ = SendAsync(TunnelProtocol.CreatePong(e), _Lifetime.Token);
                    break;
                case TunnelMessageTypes.HttpRequest:
                    Requests.Enqueue(e.HttpRequest!);
                    CancellationTokenSource cts = new CancellationTokenSource();
                    _Streams[e.Id!] = cts;
                    _ = Task.Run(() => AnswerAsync(e.Id!, e.HttpRequest!, cts.Token), CancellationToken.None);
                    break;
                case TunnelMessageTypes.HttpCancel:
                    Cancelled.Enqueue(e.Id!);
                    if (_Streams.TryRemove(e.Id!, out CancellationTokenSource? c)) c.Cancel();
                    break;
                case TunnelMessageTypes.WsOpen:
                    OpenedChannels.Enqueue(e.Id!);
                    _ = AcceptChannels ? SendAsync(TunnelProtocol.CreateWsOpened(e.Id!), _Lifetime.Token) : SendAsync(TunnelProtocol.CreateStreamError(e.Id!, TunnelErrorCodes.LoopbackFailed, "refused", 502), _Lifetime.Token);
                    break;
                case TunnelMessageTypes.WsFrame:
                    ChannelFrames.Enqueue(e.Id + "|" + e.WsFrame!.Text);
                    _ = SendAsync(TunnelProtocol.CreateWsFrame(e.Id!, "echo:" + e.WsFrame.Text), _Lifetime.Token);
                    break;
            }
        }

        private async Task AnswerAsync(string streamId, HttpRequestPayload request, CancellationToken token)
        {
            FakeResponse response = Respond(request);
            if (response.NeverRespond) return;
            if (response.ErrorCode != null)
            {
                await SendAsync(TunnelProtocol.CreateStreamError(streamId, response.ErrorCode, "fake error", 502), _Lifetime.Token).ConfigureAwait(false);
                return;
            }

            await SendAsync(TunnelProtocol.CreateHttpResponseStart(streamId, new HttpResponseStartPayload { StatusCode = response.StatusCode, ContentType = response.ContentType, Headers = response.Headers }), _Lifetime.Token).ConfigureAwait(false);
            try
            {
                foreach (string chunk in response.Chunks)
                {
                    if (response.ChunkDelayMs > 0) await Task.Delay(response.ChunkDelayMs, token).ConfigureAwait(false);
                    byte[] bytes = Encoding.UTF8.GetBytes(chunk);
                    await SendAsync(TunnelProtocol.CreateHttpChunk(streamId, bytes, 0, bytes.Length), _Lifetime.Token).ConfigureAwait(false);
                }

                await SendAsync(TunnelProtocol.CreateHttpResponseEnd(streamId), _Lifetime.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _Streams.TryRemove(streamId, out _);
            }
        }

        // A canceled WebSocket send aborts the socket, so callers pass the machine's lifetime token, or the caller's
        // own token for a send the caller waits on.
        private Task SendAsync(TunnelEnvelope envelope, CancellationToken token)
        {
            return SendRawAsync(TunnelProtocol.Serialize(envelope), token);
        }

        private async Task SendRawAsync(string json, CancellationToken token)
        {
            try
            {
                await _SendLock.WaitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                if (_Socket.State == WebSocketState.Open) await _Socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, token).ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
            finally
            {
                _SendLock.Release();
            }
        }

        #endregion
    }
}

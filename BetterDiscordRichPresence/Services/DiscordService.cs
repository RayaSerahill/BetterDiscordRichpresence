using System;
using System.Diagnostics;
using System.IO;
using Dalamud.Utility;
using DiscordRPC;
using DiscordRPC.Message;

namespace BetterDiscordRichPresence.Services
{
    // Where the connection to Discord stands. Only Ready means Discord answered the handshake: an
    // initialized client can spend its whole life looking for a pipe, or waiting on one that never
    // answers.
    internal enum DiscordConnectionState
    {
        NotStarted,
        Searching,
        Handshaking,
        Ready,
    }

    internal readonly record struct DiscordConnectionStatus(
        DiscordConnectionState State,
        int RequestedPipe,
        int ConnectedPipe,
        int FailedAttempts,
        string LastProblem);

    internal sealed class DiscordService : IDisposable
    {
        private const int NoPipe = -1;

        private static DirectoryInfo WineRpcBridgePath => new(Path.Combine(Plugin.PluginInterface.AssemblyLocation.Directory!.FullName, "Resources/binaries", "WineRPCBridge.exe"));

        private readonly Plugin plugin;
        private readonly DalamudDiscordLogger rpcLogger;
        private DiscordRpcClient? rpcClient;
        private Process? rpcBridgeProcess;
        private bool bridgeStartAttempted;

        // What was last sent to Discord, so a new client can show it again. Null while nothing is shown.
        private RichPresence? lastPresence;

        // Written by DiscordRPC's events on the Discord IPC thread, read by the config window.
        private readonly object connectionLock = new();
        private DiscordConnectionState connectionState = DiscordConnectionState.NotStarted;
        private int requestedPipe = Configuration.AutomaticDiscordPipe;
        private int connectedPipe = NoPipe;
        private int failedAttempts;
        private string lastProblem = string.Empty;

        // The client was created and is looking for Discord. It says nothing about whether Discord
        // answered, GetConnectionStatus does.
        public bool IsInitialized => rpcClient?.IsInitialized == true;

        public DiscordService(Plugin plugin)
        {
            this.plugin = plugin;
            rpcLogger = new DalamudDiscordLogger(plugin.Configuration);
        }

        public void Initialize()
        {
            CreateClient();

            if (Util.IsWine() && plugin.Configuration.RPCBridgeEnabled && !bridgeStartAttempted)
            {
                bridgeStartAttempted = true;
                StartWineRpcBridge();
            }
        }

        private void CreateClient()
        {
            if (rpcClient == null || rpcClient.IsDisposed)
            {
                var pipe = plugin.Configuration.GetDiscordPipe();
                var client = new DiscordRpcClient(
                    plugin.Configuration.DiscordApp,
                    pipe: pipe,
                    logger: rpcLogger)
                {
                    SkipIdenticalPresence = true,
                };

                client.OnConnectionEstablished += OnConnectionEstablished;
                client.OnConnectionFailed += OnConnectionFailed;
                client.OnReady += OnReady;
                client.OnClose += OnClose;
                client.OnError += OnError;

                lock (connectionLock)
                {
                    rpcClient = client;
                    requestedPipe = pipe;
                    SetDisconnected(DiscordConnectionState.NotStarted);
                }
            }

            if (rpcClient.IsInitialized)
                return;

            // Both happen before Initialize, which starts the IPC thread that may report back at once
            lock (connectionLock)
                connectionState = DiscordConnectionState.Searching;

            LogInformation(
                "Looking for Discord on IPC {Pipes} (requested: {RequestedPipe}).",
                DescribePipeSearch(requestedPipe),
                DescribePipe(requestedPipe));

            rpcClient.Initialize();
        }

        // The client only reads its pipe when it is created, so a new pipe needs a new client.
        // Whatever Discord was showing is sent again through it, and DiscordRPC holds it until
        // Discord is ready. Nothing to do when no client was ever made: the first one uses the new pipe.
        public void Reconnect()
        {
            if (rpcClient == null)
                return;

            var presence = lastPresence;
            LogInformation(
                "The IPC pipe was changed to {Pipe}, reconnecting to Discord.",
                DescribePipe(plugin.Configuration.GetDiscordPipe()));

            DisposeClient();
            CreateClient();

            if (presence != null)
                rpcClient!.SetPresence(presence);
        }

        private void DisposeClient()
        {
            DiscordRpcClient? client;
            lock (connectionLock)
            {
                client = rpcClient;
                rpcClient = null;
                SetDisconnected(DiscordConnectionState.NotStarted);
            }

            if (client == null)
                return;

            client.OnConnectionEstablished -= OnConnectionEstablished;
            client.OnConnectionFailed -= OnConnectionFailed;
            client.OnReady -= OnReady;
            client.OnClose -= OnClose;
            client.OnError -= OnError;
            client.Dispose();
        }

        private void StartWineRpcBridge()
        {
            try
            {
                var bridgeProcessName = Path.GetFileNameWithoutExtension(WineRpcBridgePath.Name);
                var existingBridge = Process.GetProcessesByName(bridgeProcessName);
                if (existingBridge.Length > 0)
                {
                    Plugin.Log.Information($"Wine RPC Bridge already running (PID: {existingBridge[0].Id}).");
                    rpcBridgeProcess = existingBridge[0];
                    return;
                }

                if (!File.Exists(WineRpcBridgePath.FullName))
                {
                    Plugin.Log.Warning($"Wine RPC Bridge not found at {WineRpcBridgePath.FullName}.");
                    return;
                }

                rpcBridgeProcess = Process.Start(new ProcessStartInfo
                {
                    FileName = WineRpcBridgePath.FullName,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });

                if (rpcBridgeProcess != null)
                    Plugin.Log.Information($"Started Wine RPC Bridge (PID: {rpcBridgeProcess.Id}).");
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Failed to start Wine RPC Bridge.");
            }
        }

        public void SetPresence(RichPresence presence)
        {
            Initialize();
            rpcClient?.SetPresence(presence);
            lastPresence = presence;
        }

        public void ClearPresence()
        {
            if (rpcClient == null)
                return;

            CreateClient();
            rpcClient.ClearPresence();
            lastPresence = null;
        }

        public DiscordConnectionStatus GetConnectionStatus()
        {
            lock (connectionLock)
            {
                return new DiscordConnectionStatus(
                    connectionState,
                    requestedPipe,
                    connectedPipe,
                    failedAttempts,
                    lastProblem);
            }
        }

        // Turning logging on midway would leave the log without the connection it already has
        internal void LogConnectionStatus()
        {
            var status = GetConnectionStatus();
            LogInformation(
                "Discord logging is on. Requested IPC pipe: {Pipe}. Connection: {Connection}.",
                DescribePipe(plugin.Configuration.GetDiscordPipe()),
                DescribeConnection(status));
        }

        public void Dispose()
        {
            rpcBridgeProcess?.Dispose();
            DisposeClient();
        }

        // DiscordRPC's events arrive on the Discord IPC thread. One from a client that was already
        // replaced or disposed is ignored, it would only overwrite the state of the current one.

        private void OnConnectionEstablished(object sender, ConnectionEstablishedMessage args)
        {
            var pipe = ReadConnectedPipe(args);
            DiscordConnectionState previousState;
            int previousPipe;
            int requested;

            lock (connectionLock)
            {
                if (!ReferenceEquals(sender, rpcClient))
                    return;

                previousState = connectionState;
                previousPipe = connectedPipe;
                requested = requestedPipe;
                connectionState = DiscordConnectionState.Handshaking;
                connectedPipe = pipe;
                failedAttempts = 0;
                lastProblem = string.Empty;
            }

            LogSilentDisconnect(previousState, previousPipe);
            LogInformation(
                "Connected to Discord IPC pipe {ConnectedPipe} (requested: {RequestedPipe}), waiting for the handshake.",
                pipe,
                DescribePipe(requested));

            if (requested != Configuration.AutomaticDiscordPipe && pipe != requested)
                LogWarning(
                    "IPC pipe {RequestedPipe} did not answer, DiscordRPC moved on to pipe {ConnectedPipe}.",
                    requested,
                    pipe);
        }

        private void OnConnectionFailed(object sender, ConnectionFailedMessage args)
        {
            DiscordConnectionState previousState;
            int previousPipe;
            int attempts;
            int requested;

            lock (connectionLock)
            {
                if (!ReferenceEquals(sender, rpcClient))
                    return;

                previousState = connectionState;
                previousPipe = connectedPipe;
                requested = requestedPipe;
                SetDisconnected(DiscordConnectionState.Searching);
                attempts = ++failedAttempts;
                lastProblem = $"No Discord IPC pipe answered on {DescribePipeSearch(requested)}.";
            }

            LogSilentDisconnect(previousState, previousPipe);

            // DiscordRPC keeps trying, up to once a minute. Only the first miss is worth a line,
            // the Debug tab counts the rest.
            if (attempts == 1)
                LogWarning(
                    "Could not reach Discord on IPC {Pipes} (requested: {RequestedPipe}). Discord may not be running. Retrying in the background.",
                    DescribePipeSearch(requested),
                    DescribePipe(requested));
        }

        private void OnReady(object sender, ReadyMessage args)
        {
            int pipe;
            lock (connectionLock)
            {
                if (!ReferenceEquals(sender, rpcClient))
                    return;

                connectionState = DiscordConnectionState.Ready;
                pipe = connectedPipe;
                failedAttempts = 0;
                lastProblem = string.Empty;
            }

            LogInformation(
                "Discord is ready on IPC pipe {ConnectedPipe} (RPC version {Version}).",
                pipe,
                args?.Version ?? 0);
        }

        private void OnClose(object sender, CloseMessage args)
        {
            DiscordConnectionState previousState;
            int pipe;

            lock (connectionLock)
            {
                if (!ReferenceEquals(sender, rpcClient))
                    return;

                previousState = connectionState;
                pipe = connectedPipe;
                SetDisconnected(DiscordConnectionState.Searching);
                lastProblem = $"Discord closed the connection on pipe {pipe}: ({args?.Code}) {args?.Reason}";
            }

            if (previousState == DiscordConnectionState.Ready)
                LogWarning(
                    "Discord closed the connection on IPC pipe {ConnectedPipe}: ({Code}) {Reason}. Reconnecting.",
                    pipe,
                    args?.Code ?? 0,
                    args?.Reason ?? string.Empty);
            else
                LogError(
                    "Discord refused the handshake on IPC pipe {ConnectedPipe}: ({Code}) {Reason}. Retrying.",
                    pipe,
                    args?.Code ?? 0,
                    args?.Reason ?? string.Empty);
        }

        private void OnError(object sender, ErrorMessage args)
        {
            DiscordConnectionState state;
            int pipe;

            lock (connectionLock)
            {
                if (!ReferenceEquals(sender, rpcClient))
                    return;

                state = connectionState;
                pipe = connectedPipe;
                lastProblem = $"Discord reported an error on pipe {pipe}: ({args?.Code}) {args?.Message}";
            }

            if (state == DiscordConnectionState.Ready)
                LogError(
                    "Discord reported an error on IPC pipe {ConnectedPipe}: ({Code}) {Message}",
                    pipe,
                    args?.Code.ToString() ?? string.Empty,
                    args?.Message ?? string.Empty);
            else
                LogError(
                    "Discord reported an error during the handshake on IPC pipe {ConnectedPipe}: ({Code}) {Message}",
                    pipe,
                    args?.Code.ToString() ?? string.Empty,
                    args?.Message ?? string.Empty);
        }

        // A pipe that simply goes away sends no close message. DiscordRPC just tries to connect
        // again, so the next attempt is the first sign that the old connection is gone.
        private void LogSilentDisconnect(DiscordConnectionState previousState, int previousPipe)
        {
            if (previousState == DiscordConnectionState.Ready)
                LogWarning(
                    "Lost the connection to Discord on IPC pipe {ConnectedPipe}. Reconnecting.",
                    previousPipe);
            else if (previousState == DiscordConnectionState.Handshaking)
                LogError(
                    "IPC pipe {ConnectedPipe} closed before Discord answered the handshake.",
                    previousPipe);
        }

        // Callers hold connectionLock
        private void SetDisconnected(DiscordConnectionState state)
        {
            connectionState = state;
            connectedPipe = NoPipe;

            if (state == DiscordConnectionState.NotStarted)
            {
                failedAttempts = 0;
                lastProblem = string.Empty;
            }
        }

        // DiscordRPC 1.6.1.70 reads the pipe number from the pipe's name together with the dash in
        // front of it, so discord-ipc-1 comes back as -1. Pipe 0 is the only one it gets right.
        // It also marks ConnectedPipe obsolete, but it is the only place that says which pipe answered.
#pragma warning disable CS0618
        private static int ReadConnectedPipe(ConnectionEstablishedMessage? args)
            => args == null ? NoPipe : Math.Abs(args.ConnectedPipe);
#pragma warning restore CS0618

        internal static string DescribePipe(int pipe)
            => pipe == Configuration.AutomaticDiscordPipe ? "automatic" : $"pipe {pipe}";

        // DiscordRPC does not stop at the pipe it was given: it starts there and tries the next
        // nine after it. Automatic starts at pipe 0.
        private static string DescribePipeSearch(int pipe)
        {
            var first = Math.Max(pipe, 0);
            return $"pipes {first} to {first + Configuration.HighestDiscordPipe}";
        }

        internal static string DescribeConnection(DiscordConnectionStatus status)
            => status.State switch
            {
                DiscordConnectionState.Ready => $"ready on pipe {status.ConnectedPipe}",
                DiscordConnectionState.Handshaking => $"connected to pipe {status.ConnectedPipe}, waiting for the handshake",
                DiscordConnectionState.Searching when status.FailedAttempts > 0
                    => $"looking for Discord, {status.FailedAttempts} failed {(status.FailedAttempts == 1 ? "attempt" : "attempts")}",
                DiscordConnectionState.Searching => "looking for Discord",
                _ => "not started",
            };

        private void LogInformation(string messageTemplate, params object[] values)
        {
            if (plugin.Configuration.DiscordDebugLogging)
                Plugin.Log.Information("[Discord] " + messageTemplate, values);
        }

        private void LogWarning(string messageTemplate, params object[] values)
        {
            if (plugin.Configuration.DiscordDebugLogging)
                Plugin.Log.Warning("[Discord] " + messageTemplate, values);
        }

        private void LogError(string messageTemplate, params object[] values)
        {
            if (plugin.Configuration.DiscordDebugLogging)
                Plugin.Log.Error("[Discord] " + messageTemplate, values);
        }
    }
}

using UnityEngine;

namespace CycloneGames.Networking.LiteNetLib
{
    /// <summary>
    /// Hosts a <see cref="LiteNetLibTransport"/> inside a Unity scene. This is the only type in
    /// the package that references the engine; a headless host constructs the transport directly.
    /// </summary>
    /// <remarks>
    /// Both lifecycle hooks are optional. Disable <c>Initialize On Awake</c> to build the
    /// transport at a chosen moment, and disable <c>Poll In Update</c> to drive
    /// <see cref="LiteNetLibTransport.PollEvents"/> from another loop.
    /// </remarks>
    [DisallowMultipleComponent]
    [AddComponentMenu("CycloneGames/Networking/LiteNetLib Transport Pump")]
    public sealed class LiteNetLibTransportPump : MonoBehaviour
    {
        [Header("Lifecycle")]
        [SerializeField] private bool _initializeOnAwake = true;
        [SerializeField] private bool _pollInUpdate = true;

        [Header("Endpoint")]
        [SerializeField] private ushort _port = 9050;
        [SerializeField] private string _remoteHost = "127.0.0.1";
        [SerializeField] private string _connectionKey = string.Empty;

        [Header("Limits")]
        [SerializeField, Range(1, 1024)] private int _maxConnections = 64;
        [SerializeField] private int _updateIntervalMs = 15;
        [SerializeField] private int _disconnectTimeoutMs = 5000;

        private LiteNetLibTransport _transport;

        public LiteNetLibTransport Transport => _transport;

        /// <summary>
        /// True once <see cref="Initialize()"/> has built the transport. With
        /// <c>Initialize On Awake</c> disabled this stays false until the owner calls it.
        /// </summary>
        public bool IsInitialized => _transport != null;

        /// <summary>
        /// Builds the transport from inspector values. Repeat calls return the existing instance.
        /// </summary>
        public LiteNetLibTransport Initialize()
        {
            return Initialize(null);
        }

        /// <summary>
        /// Builds the transport from the supplied options and ignores inspector values. Repeat
        /// calls return the existing instance without rebuilding it.
        /// </summary>
        public LiteNetLibTransport Initialize(LiteNetLibTransportOptions options)
        {
            if (_transport != null)
            {
                return _transport;
            }

            _transport = new LiteNetLibTransport(options ?? BuildOptions());
            return _transport;
        }

        private void Awake()
        {
            if (_initializeOnAwake)
            {
                Initialize();
            }
        }

        private void Update()
        {
            if (_pollInUpdate && _transport != null)
            {
                _transport.PollEvents();
            }
        }

        private void OnDestroy()
        {
            _transport?.Dispose();
            _transport = null;
        }

        private LiteNetLibTransportOptions BuildOptions()
        {
            return new LiteNetLibTransportOptions
            {
                Port = _port,
                RemoteHost = _remoteHost,
                ConnectionKey = _connectionKey,
                MaxConnections = _maxConnections,
                UpdateIntervalMs = _updateIntervalMs,
                DisconnectTimeoutMs = _disconnectTimeoutMs,
            };
        }
    }
}

// Unity 4's networking is only reached from the PlayStation sample code. These stand-ins say "not connected".
using System;
using UnityEngine;

namespace JazzShim
{
    public enum NetworkConnectionError { NoError = 0, ConnectionFailed = 14 }
    public enum NetworkDisconnection { Disconnected = 19, LostConnection = 20 }
    public enum NetworkPeerType { Disconnected, Server, Client, Connecting }
    public enum RPCMode { Server = 0, Others = 1, All = 2, OthersBuffered = 5, AllBuffered = 6 }
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)] public sealed class RPC : Attribute { }
    public struct NetworkPlayer
    {
        public string ipAddress { get { return ""; } }
        public int port { get { return 0; } }
    }
    public static class Network
    {
        public static bool isClient { get { return false; } }
        public static bool isServer { get { return false; } }
        public static NetworkPeerType peerType { get { return NetworkPeerType.Disconnected; } }
        public static NetworkPlayer[] connections { get { return new NetworkPlayer[0]; } }
        public static NetworkConnectionError Connect(string ip, int port) { return NetworkConnectionError.ConnectionFailed; }
        public static NetworkConnectionError InitializeServer(int n, int port, bool nat) { return NetworkConnectionError.ConnectionFailed; }
        public static void Disconnect(int timeout) { }
        public static void DestroyPlayerObjects(NetworkPlayer p) { }
        public static void RemoveRPCs(NetworkPlayer p) { }
    }
    public class NetworkView : MonoBehaviour
    {
        public void RPC(string name, RPCMode mode, params object[] args) { }
    }
}

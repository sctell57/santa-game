using System.Threading.Tasks;

namespace EvilSanta.Net
{
    /// <summary>
    /// Online play through Unity Relay (join codes, works through home routers, not tied to Steam,
    /// so it carries over to Xbox). Implemented in the EvilSanta.Online assembly, which only compiles
    /// once the Multiplayer Services package is installed. If it isn't, LAN play still works.
    /// </summary>
    public interface IOnlineSessions
    {
        /// <summary>Create a session and start hosting. Returns the join code.</summary>
        Task<string> HostAsync(int maxPlayers);
        /// <summary>Join a session by code and connect as a client.</summary>
        Task JoinAsync(string code);
        /// <summary>Leave the current session (stops the network). Safe when not in one.</summary>
        Task LeaveAsync();
        bool InSession { get; }
    }

    public static class OnlineSessions
    {
        /// <summary>Null if the Multiplayer Services package isn't installed.</summary>
        public static IOnlineSessions Provider { get; set; }
    }
}

using System;
using System.Threading.Tasks;
using EvilSanta.Net;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace EvilSanta.Online
{
    /// <summary>
    /// Online sessions through Unity's Multiplayer Services: anonymous sign-in, a Relay-backed
    /// session with a join code, and Netcode started automatically (host or client).
    /// Relay is platform-neutral, so the same code works on Steam and Xbox builds; Steam invites
    /// can be layered on later by passing the join code through a Steam lobby.
    /// Needs the project linked to Unity Cloud (Edit > Project Settings > Services).
    /// </summary>
    public class RelaySessions : IOnlineSessions
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => OnlineSessions.Provider = new RelaySessions();

        ISession session;

        public bool InSession => session != null;

        static async Task SignInAsync()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
#if UNITY_EDITOR
                // Multiplayer Play Mode runs several players on one PC; give each its own anonymous account.
                options.SetProfile("elf" + UnityEngine.Random.Range(0, 1000000));
#endif
                await UnityServices.InitializeAsync(options);
            }
            while (UnityServices.State == ServicesInitializationState.Initializing) await Task.Yield();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public async Task<string> HostAsync(int maxPlayers)
        {
            await LeaveAsync();
            await SignInAsync();
            var options = new SessionOptions { MaxPlayers = maxPlayers }.WithRelayNetwork();
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            return session.Code;
        }

        public async Task JoinAsync(string code)
        {
            await LeaveAsync();
            await SignInAsync();
            session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
        }

        public async Task LeaveAsync()
        {
            ISession s = session;
            session = null;
            if (s == null) return;
            try { await s.LeaveAsync(); }
            catch (Exception e) { Debug.LogWarning("[Evil Santa] Leaving the session: " + e.Message); }
        }
    }
}

using DiscordRPC;
using NLog;
using System;

namespace DTToolKit.Services
{
    /// <summary>
    /// Owns the optional Discord Rich Presence connection for the app process.
    /// A missing application ID or a closed Discord client is treated as a normal state.
    /// </summary>
    public sealed class DiscordPresenceService : IDisposable
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private DiscordRpcClient _client;
        internal static RichPresence CreatePresence(string largeImageKey) => new RichPresence
        {
            Details = "Tweaking System Performance",
            State = "Configuring Windows Settings",
            Timestamps = Timestamps.Now,
            Assets = string.IsNullOrWhiteSpace(largeImageKey) ? null : new Assets
            {
                LargeImageKey = largeImageKey,
                LargeImageText = "Dynamic Tweaks"
            }
        };

        public bool TryStart(string applicationId, string largeImageKey)
        {
            if (string.IsNullOrWhiteSpace(applicationId))
            {
                Logger.Info("Discord Rich Presence is disabled because no application ID is configured.");
                return false;
            }

            if (!ulong.TryParse(applicationId, out _))
            {
                Logger.Warn("Discord Rich Presence application ID is not a valid numeric ID.");
                return false;
            }

            try
            {
                _client = new DiscordRpcClient(applicationId);
                if (!_client.Initialize())
                {
                    _client.Dispose();
                    _client = null;
                    return false;
                }

                // Publish once per session. Navigation and game launches stay private.
                _client.SetPresence(CreatePresence(largeImageKey));

                Logger.Info("Discord Rich Presence initialized.");
                return true;
            }
            catch (Exception exception)
            {
                Logger.Debug(exception, "Discord Rich Presence is unavailable.");
                Dispose();
                return false;
            }
        }

        public void Dispose()
        {
            try
            {
                _client?.Dispose();
            }
            catch (Exception exception)
            {
                Logger.Debug(exception, "Discord Rich Presence cleanup failed.");
            }
            finally
            {
                _client = null;
            }
        }
    }
}

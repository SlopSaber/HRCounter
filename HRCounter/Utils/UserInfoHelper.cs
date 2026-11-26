using System;
using System.Threading;
using System.Threading.Tasks;
using IPA.Logging;
using Legato.Platform;
using SiraUtil.Zenject;
using Zenject;

namespace HRCounter.Utils;

internal class UserInfoHelper : IAsyncInitializable
{
    private const int RETRY = 5;

    [Inject]
    private readonly Logger _logger = null!;

    [Inject]
    private readonly NativePlatformService _platform = null!;

    public UserIdentity? UserInfo { get; private set; }

    Task IAsyncInitializable.InitializeAsync(CancellationToken token) => LoadUserInfo(token);

    private async Task LoadUserInfo(CancellationToken token)
    {
        for (var i = 0; i < RETRY; i++)
        {
            try
            {
                token.ThrowIfCancellationRequested();
                if (i > 0)
                {
                    await Task.Delay((int)(1000 * Math.Pow(2, i)), token);
                }

                var user = await new PlatformAuthentication(_platform).GetIdentity(token);
                if (!string.IsNullOrEmpty(user.UserId) && user.UserId != "0")
                {
                    UserInfo = user;
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                // we exit
                _logger.Debug("LoadUserInfo cancelled");
                return;
            }
            catch (Exception e)
            {
                _logger.Warn($"Failed to load user info ({i + 1}/{RETRY}): {e.Message}");
                _logger.Warn(e);
            }
        }

        _logger.Warn("Failed to load user info after all retries");
    }
}

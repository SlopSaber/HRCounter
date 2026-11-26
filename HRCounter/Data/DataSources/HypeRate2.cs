using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using HRCounter.Configuration;
using HRCounter.Data.DataSources.Base;
using HRCounter.Web.WebSocket.EventArgs;
using IPA.Utilities.Async;
using Legato.Platform;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
#if !BEAT_SABER_1_29_0 && !LEGATO_BEFORE_MULTIPLAYER
using Steamworks;
#endif
using Zenject;
using Logger = IPA.Logging.Logger;

namespace HRCounter.Data.DataSources;

internal class HypeRate2 : WebSocketSource
{
    private const string URL = "wss://hrcounter.skyqe.net/proxy/hyperate";
    // private const string URL = "ws://127.0.0.1:8787/proxy/hyperate";

    private const string USER_PLATFORM_HEADER = "X-User-Platform";
    private const string USER_ID_HEADER = "X-User-ID";
    private const string USER_TOKEN_HEADER = "X-User-Token";
    private const string HYPERATE_ID_HEADER = "X-HypeRate-ID";

    [Inject]
    private readonly PluginConfig _config = null!;

    [Inject]
    private readonly Logger _logger = null!;

    [Inject]
    private readonly NativePlatformService _platformService = null!;

    protected override string Url => URL;

    private string _platform = "";
    private string _userId = "";
    private string _ticket = "";
    private string _hyperateId = "";
#if !BEAT_SABER_1_29_0 && !LEGATO_BEFORE_MULTIPLAYER
    private HAuthTicket _steamTicket = HAuthTicket.Invalid;
#endif

    protected override bool Validate()
    {
        if (string.IsNullOrWhiteSpace(_config.HypeRateSessionID))
        {
            _logger.Warn("HypeRate Session ID not set");
            return false;
        }

        _hyperateId = _config.HypeRateSessionID;
        return true;
    }

    protected override Task<bool> PrepareBeforeConnect(CancellationToken token)
        => UnityMainThreadTaskScheduler.Factory.StartNew(() => PrepareAuthentication(token), token).Unwrap();

    private async Task<bool> PrepareAuthentication(CancellationToken token)
    {
        var authentication = new PlatformAuthentication(_platformService);
#if LEGATO_BEFORE_MULTIPLAYER
        var userInfo = await authentication.GetIdentity(token);
        var userId = userInfo.UserId;
        var platform = userInfo.Platform;
#else
        var userInfo = await authentication.GetGameUserInfo(token);
        var userId = userInfo?.platformUserId;
        var platform = userInfo?.platform switch
        {
            UserInfo.Platform.Steam => AuthenticationPlatform.Steam,
            UserInfo.Platform.Oculus => AuthenticationPlatform.Meta,
            _ => AuthenticationPlatform.Unknown
        };
#endif
        if (string.IsNullOrEmpty(userId) || userId == "0")
        {
            _logger.Warn("HypeRate requires a signed-in platform user");
            return false;
        }

        switch (platform)
        {
            case AuthenticationPlatform.Steam:
                _platform = "steam";
                break;
            case AuthenticationPlatform.Meta:
                _platform = "oculus";
                break;
            default:
                _logger.Notice($"Unsupported platform: {platform}");
                return false;
        }

#if LEGATO_BEFORE_MULTIPLAYER
        var authToken = await authentication.GetLegacyToken(token);
#else
        var authToken = await GetProxyProof(userInfo!, token);
#endif
        if (string.IsNullOrEmpty(authToken))
        {
            _logger.Warn("HypeRate could not retrieve a platform token");
            return false;
        }

        _userId = userId!;
        _ticket = platform == AuthenticationPlatform.Steam ? authToken.Replace("-", "") : authToken;
        return true;
    }

#if !LEGATO_BEFORE_MULTIPLAYER
    private Task<string> GetProxyProof(UserInfo userInfo, CancellationToken token)
    {
#if !BEAT_SABER_1_29_0
        if (userInfo.platform == UserInfo.Platform.Steam)
            return RequestSteamTicket(token);
#endif
        var provider = new PlatformAuthenticationTokenProvider(_platformService, userInfo);
        return Legato.Platform.NativePlatformToken.CrossPlatform(provider, token);
    }
#endif

#if !BEAT_SABER_1_29_0 && !LEGATO_BEFORE_MULTIPLAYER
    private async Task<string> RequestSteamTicket(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var callback = Callback<GetTicketForWebApiResponse_t>.Create(response =>
        {
            if (response.m_hAuthTicket != _steamTicket) return;

            if (response.m_eResult != EResult.k_EResultOK || response.m_rgubTicket == null ||
                response.m_cubTicket <= 0 || response.m_cubTicket > response.m_rgubTicket.Length)
            {
                result.TrySetException(new InvalidOperationException($"Steam ticket request failed: {response.m_eResult}"));
                return;
            }

            result.TrySetResult(BitConverter.ToString(response.m_rgubTicket, 0, response.m_cubTicket));
        });

        // The proxy verifies a Steam ticket through BeatSaver's web API.
        _steamTicket = SteamUser.GetAuthTicketForWebApi(string.Empty);
        if (_steamTicket == HAuthTicket.Invalid)
            throw new InvalidOperationException("Steam did not issue a web authentication ticket");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var registration = timeout.Token.Register(() => result.TrySetCanceled());
        try
        {
            var proof = await result.Task;
            token.ThrowIfCancellationRequested();
            return proof;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Steam web authentication ticket timed out");
        }
    }
#endif

    protected override Task FinishConnectionAttempt()
    {
        _ticket = "";
#if !BEAT_SABER_1_29_0 && !LEGATO_BEFORE_MULTIPLAYER
        if (_steamTicket != HAuthTicket.Invalid)
        {
            var ticket = _steamTicket;
            _steamTicket = HAuthTicket.Invalid;
            return UnityMainThreadTaskScheduler.Factory.StartNew(() =>
            {
                try
                {
                    SteamUser.CancelAuthTicket(ticket);
                }
                catch (InvalidOperationException exception) when (exception.Message == "Steamworks is not initialized.")
                {
                }
            });
        }
#endif
        return Task.CompletedTask;
    }

    protected override void ConfigureWebSocket(ClientWebSocketOptions options)
    {
        base.ConfigureWebSocket(options);
        // options.KeepAliveInterval = TimeSpan.FromSeconds(15);
        options.SetRequestHeader(USER_ID_HEADER, _userId);
        options.SetRequestHeader(USER_PLATFORM_HEADER, _platform);
        options.SetRequestHeader(USER_TOKEN_HEADER, _ticket);
        options.SetRequestHeader(HYPERATE_ID_HEADER, _hyperateId);
    }

    protected override void OnMessageReceived(WebSocketMessageEventArgs args)
    {
        try
        {
            //{"topic":"hr:6956","event":"hr_update","payload":{"hr":88},"ref":null}
            var obj = JObject.Parse(args.Message);
            if (obj["event"]?.ToString() == "hr_update")
            {
                var hr = obj["payload"]?["hr"]?.ToObject<int>();
                if (hr != null)
                {
                    OnHeartRateDataReceived(hr.Value);
                }
                else
                {
                    _logger.Warn("HypeRate message missing hr field");
                    _logger.Debug(args.Message);
                }
            }
        }
        catch (JsonException e)
        {
            _logger.Warn("Failed to parse HypeRate json message");
            _logger.Warn(e);
            _logger.Debug(args.Message);
        }
        catch (Exception e)
        {
            _logger.Warn("Failed to handle HypeRate message");
            _logger.Warn(e);
        }
    }
}

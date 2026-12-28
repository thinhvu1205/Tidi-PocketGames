using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

public class Database
{
    public static Database DB
    {
        get { _MainDB ??= new(); return _MainDB; }
        private set => _MainDB = value;
    }
    private static Database _MainDB;
    private Database() { }
    public enum LOGIN_TYPE { NONE = -1, NORMAL = 0, PLAYNOW = 1, FACEBOOK = 2, FACEBOOK_INSTANT = 3, APPLE_ID = 4, REG_ACC = 5 }
    public enum WITHDRAW_STATUS { UNSPECIFIED = 0, PENDING = 1, REJECTED = 2, APPROVED = 3, PROCESSING = 4, COMPLETED = 5, FAILED = 6, REFUNDED = 7, CANCELLED = 8, UNCONFIRMED = 9 }
#if UNITY_ANDROID
    public const string PLATFORM = "PLATFORM_ANDROID";
#elif UNITY_IOS
    public const string PLATFORM = "PLATFORM_IOS";
#else 
    public const string PLATFORM = "";
#endif
    public const string BASE_URL = "https://rubyclubph.com/", USERNAME = "USERNAME", PASSWORD = "PASSWORD", PUBLISHER = "rubyclub_001",
        PU_MAIL = "PopupMail", PU_ANNOUNCEMENT = "PopupAnnouncement", PU_ACCOUNT = "PopupAccount", PU_SUPPORT = "PopupSupport",
        PU_UPGRADE_ACCOUNT = "PopupUpgradeAccount", PU_VIP = "PopupVip", PU_BANNER = "PopupBanner", PU_DEPOSIT = "PopupDeposit",
        PU_WITHDRAW = "PopupWithdraw", PU_RULE_CASH_FLOW = "PopupRuleCashFlow", MAIN_SCENE = "MainScene", PLATFORM_ID = "2",
        STORED_IS_INSTALL_SENT = "IsInstallSent";
    public Dictionary<int, GameInfo> GamesInfoD = new();
    public List<VipInfo> VipVIs = new();
    public List<PaymentChannel> DepositPCs = new(), WithdrawPCs = new();
    public List<HistoryWithdrawInfo> WithdrawHWIs = new();
    public List<InAppPurchase> DataIAPs = new();
    public LOGIN_TYPE LoginType = LOGIN_TYPE.NORMAL;
    public string PlayToken = "", Username, UserId, Currency, SocialTelegram, SocialMessenger, SupportTelegram, SupportMessenger,
        LiveChatUrl, LiveChatInboxId, LiveChatToken = "";
    public double Asset, TotalDeposit, TotalBet, RequiredBet;
    public int VipLevel;
    public bool IsMusic, IsSound, IsOfficial, IsShowShop, IsHaveLiveChat;
    private readonly SemaphoreSlim _GameIconGateSS = new(6, 6), _BannerGateSS = new(6, 6);

    public async UniTask DownloadAndCacheGameIcons(GameInfo _aGI, CancellationToken _aCT = default, Action _onCompleteCb = null)
    {
        await _GameIconGateSS.WaitAsync(_aCT); // max 6 in flight
        try
        {
            using UnityWebRequest aUWR = UnityWebRequestTexture.GetTexture(_aGI.ImageUrl);
            aUWR.downloadHandler = new DownloadHandlerBuffer();
            aUWR.timeout = 30;
            await aUWR.SendWebRequest().WithCancellation(_aCT);
            if (!GamesInfoD.TryGetValue(_aGI.Id, out GameInfo currentGI) || currentGI != _aGI) return; // game list was reloaded while downloading
            if (aUWR.result == UnityWebRequest.Result.Success)
            {
                byte[] rawBytes = aUWR.downloadHandler.data;
                Texture2D resultT2D = WebP.Texture2DExt.CreateTexture2DFromWebP(rawBytes, lMipmaps: false, lLinear: false, out WebP.Error aE);
                if (aE == WebP.Error.Success)
                {
                    _aGI.IconS = Sprite.Create(resultT2D, new Rect(0, 0, resultT2D.width, resultT2D.height), new Vector2(0.5f, 0.5f), 100f);
                    _onCompleteCb?.Invoke();
                }
                else Debug.LogError("|   ) )=3 WebP decode failed | " + _aGI.ImageUrl + " | " + aE);
            }
        }
        finally { _GameIconGateSS.Release(); }
    }
    public async UniTask DownloadBanners(string _bannerImageUrl, CancellationToken _aCT = default, Action<Sprite> _onCompleteCb = null)
    {
        await _BannerGateSS.WaitAsync(_aCT);
        try
        {
            using UnityWebRequest aUWR = UnityWebRequestTexture.GetTexture(_bannerImageUrl);
            aUWR.downloadHandler = new DownloadHandlerBuffer();
            aUWR.timeout = 30;
            await aUWR.SendWebRequest().WithCancellation(_aCT);
            if (aUWR.result == UnityWebRequest.Result.Success)
            {
                byte[] rawBytes = aUWR.downloadHandler.data;
                Texture2D resultT2D = WebP.Texture2DExt.CreateTexture2DFromWebP(rawBytes, lMipmaps: false, lLinear: false, out WebP.Error aE);
                if (aE == WebP.Error.Success)
                    _onCompleteCb?.Invoke(Sprite.Create(resultT2D, new Rect(0, 0, resultT2D.width, resultT2D.height), new Vector2(0.5f, 0.5f), 100f));
                else Debug.LogError("|   ) )=3 WebP decode failed | " + _bannerImageUrl + " | " + aE);
            }
        }
        catch (Exception aE) { Debug.LogError("|   ) )=3 banner download failed | " + _bannerImageUrl + " | " + aE.Message); }
        finally { _BannerGateSS.Release(); }
    }
    public void ClearGames()
    {
        foreach (GameInfo aGI in GamesInfoD.Values) DestroySprite(aGI.IconS);
        GamesInfoD.Clear();
    }
    public static void DestroySprite(Sprite _aS)
    {   // destroying a sprite does not destroy its texture, both are needed
        if (_aS == null) return;
        UnityEngine.Object.Destroy(_aS.texture);
        UnityEngine.Object.Destroy(_aS);
    }
    public bool IsLoggedIn() => !string.IsNullOrEmpty(PlayToken);
    public static string FormatTime(double _seconds)
    {
        int t = Mathf.FloorToInt((float)_seconds);
        return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    }
    public static string FormatDateTime(string _original, bool _isLineSeparation = true)
    {
        DateTime aDT = DateTimeOffset.Parse(_original, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToLocalTime().DateTime;
        string time = aDT.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLower(), date = aDT.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return time + (_isLineSeparation ? "\n" : " ") + date;
    }
    public static string FormatNumber(double _number) => string.Format("{0:n0}", _number);
    public static string FormatAndShortenNumber(double _number, int _floatPartLength = 2, long _minShortenedValue = 1000, bool _isHaveSpace = true)
    {
        double absolute = _number < 0 ? -_number : _number;
        if (absolute < Mathf.Abs(_minShortenedValue)) return FormatNumber(_number);
        string input = absolute.ToString(), floatPart = "", shortenedChar = "";
        int idNumberNextToDotFromTail = 0, intPart = 0, k = 1000, m = 1000000, b = 1000000000;
        if (absolute >= b)
        {
            shortenedChar = "B";
            intPart = (int)(absolute / b);
            idNumberNextToDotFromTail = absolute.ToString().Length - 9;
        }
        else if (absolute >= m)
        {
            shortenedChar = "M";
            intPart = (int)(absolute / m);
            idNumberNextToDotFromTail = absolute.ToString().Length - 6;
        }
        else
        {
            if (absolute < k) return FormatNumber(_number);
            shortenedChar = "K";
            intPart = (int)(absolute / k);
            idNumberNextToDotFromTail = absolute.ToString().Length - 3;
        }
        bool foundNotZero = false;
        for (int i = idNumberNextToDotFromTail + 2; i >= idNumberNextToDotFromTail; i--)
        {
            if (!foundNotZero && input[i] == '0') continue;
            floatPart = input[i] + floatPart;
            foundNotZero = true;
        }
        if (floatPart.Length > 0)
        {
            string filteredFloatPart = _floatPartLength <= 0 ? "" : floatPart[..Mathf.Min(_floatPartLength, floatPart.Length)];
            floatPart = filteredFloatPart.Length <= 0 ? "" : ("." + filteredFloatPart);
        }
        return (_number < 0 ? "-" : "") + FormatNumber(intPart) + floatPart + (_isHaveSpace ? " " : "") + shortenedChar;
    }
}
public class GameInfo
{
    public List<GameTag> DataGTs;
    public Sprite IconS;
    public string Name, ImageUrl;
    public int Id;
    public bool IsRunShowingEffect = true;
}
public class GameTag
{
    public string Name, Slug;
    public int Id, SortOrder;
}
public class VipInfo
{
    public int Level;
    public double TotalDeposit, TotalBet;
}
public class PaymentChannel
{
    public List<DepositAccount> DepositDAs = new();
    public List<long> Amounts = new();
    public string Name;
}
public class DepositAccount
{
    public string AccountName, AccountNumber;
}
public class InAppPurchase
{
    public string ID, ProductId;
    public long Price, Amount;
    public InAppPurchase(string _id, long _price, long _amount, string _productId) { ID = _id; Price = _price; Amount = _amount; ProductId = _productId; }
}
public class BannerInfo
{
    public Sprite DownloadedS;
    public string ImageUrl, TargetDestination, TargetUrl;
    public int TargetGameId;
}
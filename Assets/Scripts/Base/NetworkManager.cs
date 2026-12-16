using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using AppleAuth;
using AppleAuth.Enums;
using AppleAuth.Extensions;
using AppleAuth.Interfaces;
using AppleAuth.Native;
// using Google;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using JO = SimpleJSON.JSONObject;

public class NetworkManager : MonoBehaviour
{
    public static NetworkManager INSTANCE { get; private set; }
    [HideInInspector] public bool UserLogout;
    private List<GameListener> _DataGLs = new();
    private bool _IsGoogleSignInInitialized;
    private IAppleAuthManager _AppleAuthManager;
    private bool _IsAppleLoginFlow = true;
    private Action<bool, string> _OnAppleIapRedeemCallback;
    private readonly HashSet<string> _DebugApiNames = new();
    public int CountTryInstallSent;

    public void AddListener(GameListener _aGL) => _DataGLs.Add(_aGL);
    public void RemoveListener(GameListener _aGL) => _DataGLs.Remove(_aGL);
    public void SendGET(string _apiName, string _tail = "", JO _dataJO = null)
    {
        StartCoroutine(sendGetRequest());
        IEnumerator sendGetRequest()
        {
            string url = Database.BASE_URL + _apiName + _tail, data = "";
            if (_dataJO != null)
            {
                data = _dataJO.ToString();
                url += "?";
                foreach (string aKey in _dataJO.Keys)
                {
                    if (!url.EndsWith("?")) url += "&";
                    url += aKey + "=" + _dataJO[aKey].ToString();
                }
            }
            using UnityWebRequest aUWR = new(url, UnityWebRequest.kHttpVerbGET);
            Debug.Log("|   ) )=3 send GET " + url + " | " + data + " | " + Database.DB.PlayToken);
            aUWR.downloadHandler = new DownloadHandlerBuffer();
            aUWR.timeout = 20;
            aUWR.SetRequestHeader("Content-Type", "application/json");
            aUWR.SetRequestHeader("Accept", "application/json");
            aUWR.SetRequestHeader("Authorization", "Bearer " + Database.DB.PlayToken);
            yield return aUWR.SendWebRequest();

            if (aUWR.result != UnityWebRequest.Result.Success) _HandleError(_apiName, aUWR);
            else if (aUWR.downloadedBytes > 0) _HandleReceivedData(_apiName, aUWR.downloadHandler.text);
        }
    }
    public void SendPOST(string _apiName, string _tail = "", JO _dataJO = null)
    {
        StartCoroutine(sendPostRequest());
        IEnumerator sendPostRequest()
        {
            string url = Database.BASE_URL + _apiName, data = _dataJO.ToString();
            using UnityWebRequest aUWR = new(url, UnityWebRequest.kHttpVerbPOST);
            Debug.Log("|   ) )=3 send POST " + url + " | " + data + " | " + Database.DB.PlayToken);
            aUWR.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(data));
            aUWR.downloadHandler = new DownloadHandlerBuffer();
            aUWR.timeout = 20;
            aUWR.SetRequestHeader("Content-Type", "application/json");
            aUWR.SetRequestHeader("Accept", "application/json");
            aUWR.SetRequestHeader("Authorization", "Bearer " + Database.DB.PlayToken);
            yield return aUWR.SendWebRequest();

            if (aUWR.result != UnityWebRequest.Result.Success) _HandleError(_apiName, aUWR);
            else if (aUWR.downloadedBytes > 0) _HandleReceivedData(_apiName, aUWR.downloadHandler.text);
        }
    }
    public void LogInOrLinkGoogle(bool _isLogin = true)
    {
        // if (!_IsGoogleSignInInitialized)
        // {
        //     GoogleSignIn.Configuration = new()
        //     {
        //         WebClientId = "344434163197-ci754vjla6kta2c540qk3lfhsnnti42o.apps.googleusercontent.com", // Web application type
        //         RequestIdToken = true, // WebClientId MUST be Web application type in Google Console, this does not work with other types
        //         UseGameSignIn = false,
        //         ForceTokenRefresh = true
        //     };
        //     _IsGoogleSignInInitialized = true;
        // }
        // GoogleSignIn.DefaultInstance.SignIn().ContinueWith(aGSIU =>
        // {
        //     if (aGSIU.IsFaulted)
        //     {
        //         foreach (Exception aE in aGSIU.Exception.InnerExceptions)
        //         {
        //             if (aE is GoogleSignIn.SignInException aSIE) Debug.LogError("|   ) )=3 Google Sign-In error: Status: " + aSIE.Status + " | Message: " + aSIE.Message);
        //             else Debug.LogError("|   ) )=3 Google Sign-In unknown error: " + aE.GetType().Name + " | Message: " + aE.Message);
        //         }
        //     }
        //     else if (aGSIU.IsCanceled) Debug.LogError("|   ) )=3 Google Sign-In was canceled");
        //     else
        //     {
        //         string googleToken = aGSIU.Result.IdToken;
        //         if (_isLogin) DataSender.LoginWithGoogle(googleToken);
        //         else DataSender.LinkGoogleAccount(googleToken);
        //     }
        // }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    public void LogInOrLinkApple(bool _isLogin = true)
    {
        if (!AppleAuthManager.IsCurrentPlatformSupported)
        {
            Debug.LogWarning("|   ) )=3 Apple Sign-In is not supported on this platform");
            UIManager.Announce("Apple Sign-In is not supported on this device!");
            return;
        }
        _IsAppleLoginFlow = _isLogin;
        Debug.Log("|   ) )=3 [APPLE_LOGIN] Step 1: Requesting nonce from server...");
        DataSender.GetAppleNonce();
    }
    private void _SignInWithAppleNative(string _nonce)
    {
        if (_AppleAuthManager == null)
        {
            PayloadDeserializer deserializer = new();
            _AppleAuthManager = new AppleAuthManager(deserializer);
        }
        Debug.Log("|   ) )=3 [APPLE_LOGIN] Step 2: Native Apple Sign-In with nonce: " + _nonce);
        AppleAuthLoginArgs loginArgs = new(LoginOptions.IncludeEmail | LoginOptions.IncludeFullName, string.IsNullOrEmpty(_nonce) ? null : _nonce);
        _AppleAuthManager.LoginWithAppleId(
            loginArgs,
            credential =>
            {
                IAppleIDCredential appleIdCredential = credential as IAppleIDCredential;
                if (appleIdCredential == null || appleIdCredential.IdentityToken == null || appleIdCredential.IdentityToken.Length == 0)
                {
                    Debug.LogError("|   ) )=3 [APPLE_LOGIN] error: IdentityToken is null or empty");
                    return;
                }
                string appleToken = Encoding.UTF8.GetString(appleIdCredential.IdentityToken, 0, appleIdCredential.IdentityToken.Length);
                string fullName = "";
                if (appleIdCredential.FullName != null)
                {
                    fullName = ((appleIdCredential.FullName.GivenName ?? "") + " " + (appleIdCredential.FullName.FamilyName ?? "")).Trim();
                }
                Debug.Log("|   ) )=3 [APPLE_LOGIN] Step 3: Got IdentityToken (len=" + appleToken.Length + ", name=" + fullName + "), sending to server...");
                if (_IsAppleLoginFlow) DataSender.LoginWithApple(appleToken, fullName);
                else DataSender.LinkAppleAccount(appleToken);
            },
            error =>
            {
                AuthorizationErrorCode authorizationErrorCode = error.GetAuthorizationErrorCode();
                Debug.LogError("|   ) )=3 [APPLE_LOGIN] native error: Code: " + authorizationErrorCode + " | Message: " + error.LocalizedDescription);
            });
    }
#if UNITY_EDITOR
    // Debug only (Editor): call Apple APIs with dummy data to read the server's response/error format.
    // Usage: enter Play mode, then right-click NetworkManager component header -> Debug/Apple API - Log Format
    // Responses are only logged with the tag [APPLE_DEBUG] and do NOT touch login state, loading UI or IAP.
    [ContextMenu("Debug/Apple API - Log Format")]
    public void DebugAppleApiFormat()
    {
        Debug.Log("|   ) )=3 [APPLE_DEBUG] Start calling Apple APIs with dummy data...");
        _DebugApiNames.Add(DataSender.APPLE_NONCE);
        _DebugApiNames.Add(DataSender.APPLE_LOGIN);
        _DebugApiNames.Add(DataSender.APPLE_IAP_REDEEM);
        SendPOST(DataSender.APPLE_NONCE, "", new());
        SendPOST(DataSender.APPLE_LOGIN, "", new() { ["token"] = "debug_token" });
        SendPOST(DataSender.APPLE_IAP_REDEEM, "", new() { ["receipt"] = "debug_receipt" });
    }
#endif

    public void RedeemAppleIap(string _receipt, Action<bool, string> _onResult)
    {
        _OnAppleIapRedeemCallback = _onResult;
        Debug.Log("|   ) )=3 [APPLE_IAP_REDEEM] Sending receipt to server (len=" + (_receipt != null ? _receipt.Length : 0) + ")");
        DataSender.RedeemAppleIap(_receipt);
    }

    private void _HandleReceivedData(string _apiName, string _data)
    {
        if (_DebugApiNames.Remove(_apiName))
        {
            Debug.Log("|   ) )=3 [APPLE_DEBUG] " + _apiName + " SUCCESS response: " + _data);
            return;
        }
        Debug.Log("|   ) )=3 " + _apiName + " | " + _data);
        switch (_apiName)
        {
            case DataSender.APPLE_NONCE:
                {
                    Debug.Log("|   ) )=3 [APPLE_NONCE] response: " + _data);
                    UIManager.INSTANCE.HideLoading();
                    string nonce = JSON.Parse(_data)["nonce"].Value;
                    _SignInWithAppleNative(nonce);
                    break;
                }
            case DataSender.APPLE_IAP_REDEEM:
                {
                    Debug.Log("|   ) )=3 [APPLE_IAP_REDEEM] success response: " + _data);
                    UIManager.INSTANCE.HideLoading();
                    DataSender.GetProfile();
                    Action<bool, string> cb = _OnAppleIapRedeemCallback;
                    _OnAppleIapRedeemCallback = null;
                    cb?.Invoke(true, _data);
                    break;
                }
            case DataSender.LOGIN:
            case DataSender.REGISTER:
            case DataSender.QUICK_PLAY:
            case DataSender.GOOGLE_LOGIN:
            case DataSender.LINK_GOOGLE_ACCOUNT:
            case DataSender.APPLE_LOGIN:
            case DataSender.LINK_APPLE_ACCOUNT:
                {
                    Database.DB.PlayToken = JSON.Parse(_data)["token"].Value;
                    Database.DB.LoginType = Database.LOGIN_TYPE.NORMAL;
                    DataSender.GetSettings();
                    DataSender.GetProfile();
                    GtmTracker.SendCompleteRegistration();
                    DataSender.SendLoginAttributes();
                    DataSender.GetLibredeskToken();
                    UIManager.INSTANCE.HideLoading();
                    break;
                }
            case DataSender.REGISTER_QUICK_PLAY:
                {
                    UIManager.Announce("Register successfully");
                    DataSender.GetSettings();
                    DataSender.GetProfile();
                    GtmTracker.SendCompleteRegistration();
                    UIManager.INSTANCE.HideLoading();
                    break;
                }
            case DataSender.SETTINGS:
                {
                    JSONNode dataJN = JSON.Parse(_data);
                    Database.DB.IsShowShop = dataJN["showShop"].AsBool;
                    JO depositJO = dataJN["depositChannels"].AsObject, withdrawJO = dataJN["withdrawChannels"].AsObject,
                        socialLinksJO = dataJN["socialLinks"].AsObject, supportLinksJO = dataJN["supportLinks"].AsObject;
                    // vip
                    Database.DB.VipVIs.Clear();
                    JSONArray vipJA = dataJN["vips"].AsArray;
                    foreach (JSONNode aJN in vipJA)
                    {
                        Database.DB.VipVIs.Add(new()
                        {
                            Level = aJN["level"].AsInt,
                            TotalDeposit = aJN["totalDeposit"].AsLong,
                            TotalBet = aJN["totalBet"].AsLong
                        });
                    }
                    // deposit
                    Database.DB.DepositPCs.Clear();
                    foreach (string key in depositJO.Keys)
                    {
                        PaymentChannel aPC = new() { Name = key };
                        JSONArray accountJA = depositJO[key]["accounts"].AsArray, amountJA = depositJO[key]["amounts"].AsArray;
                        foreach (JSONNode aJN in accountJA) aPC.DepositDAs.Add(new() { AccountName = aJN["name"].Value, AccountNumber = aJN["number"].Value });
                        foreach (JSONNode aJN in amountJA) aPC.Amounts.Add(aJN.AsLong);
                        Database.DB.DepositPCs.Add(aPC);
                    }
                    // withdraw
                    Database.DB.WithdrawPCs.Clear();
                    foreach (string key in withdrawJO.Keys)
                    {
                        PaymentChannel aPC = new() { Name = key };
                        JSONArray amountJA = withdrawJO[key]["amounts"].AsArray;
                        foreach (JSONNode aJN in amountJA) aPC.Amounts.Add(aJN.AsLong);
                        Database.DB.WithdrawPCs.Add(aPC);
                    }
                    // social and support
                    Database.DB.SocialMessenger = socialLinksJO["facebook"].Value;
                    Database.DB.SocialTelegram = socialLinksJO["telegram"].Value;
                    Database.DB.SupportMessenger = supportLinksJO["facebook"].Value;
                    Database.DB.SupportTelegram = supportLinksJO["telegram"].Value;

                    // google IAP
                    JSONArray googleIapJA = dataJN["iapShopPackages"].AsArray;
                    Database.DB.DataGIAPs.Clear();
                    foreach (JSONNode aIAP in googleIapJA)
                        Database.DB.DataGIAPs.Add(new(aIAP["id"].Value, aIAP["priceCents"].AsLong, aIAP["creditAmount"].AsLong, aIAP["googleProductId"].Value));
                    for (int i = 0; i < Database.DB.DataGIAPs.Count; i++)
                    {
                        Debug.Log("|   ) )=3 Google IAP " + i + " | ID: " + Database.DB.DataGIAPs[i].ID + " | Price: " + Database.DB.DataGIAPs[i].Price + " | Amount: " + Database.DB.DataGIAPs[i].Amount + " | ProductId: " + Database.DB.DataGIAPs[i].ProductId);
                    }
                    break;
                }
            case DataSender.PROFILE:
                {
                    JO userDataJO = JSON.Parse(_data)["user"].AsObject;
                    Database.DB.UserId = userDataJO["sid"].Value;
                    Database.DB.Username = userDataJO["name"].Value;
                    Database.DB.Asset = userDataJO["balance"].AsDouble;
                    Database.DB.Currency = userDataJO["currency"].Value;
                    Database.DB.TotalDeposit = userDataJO["totalDeposit"].AsDouble;
                    Database.DB.TotalBet = userDataJO["totalBet"].AsDouble;
                    Database.DB.RequiredBet = userDataJO["requiredBet"].AsDouble;
                    Database.DB.VipLevel = userDataJO["vipLevel"].AsInt;
                    Database.DB.IsOfficial = userDataJO["official"].AsBool;
                    break;
                }
            case DataSender.INSTALL:
                {
                    PlayerPrefs.SetInt(Database.STORED_IS_INSTALL_SENT, 1);
                    break;
                }
            case DataSender.LIBREDESK_TOKEN:
                {
                    Database.DB.LiveChatToken = JSON.Parse(_data)["token"].Value;
                    break;
                }
            case DataSender.LIVE_CHAT_SETTINGS:
                {
                    JSONNode dataJN = JSON.Parse(_data);
                    Database.DB.IsHaveLiveChat = dataJN["liveChatEnabled"].AsBool;
                    Database.DB.LiveChatUrl = dataJN["liveChatUrl"].Value;
                    Database.DB.LiveChatInboxId = dataJN["liveChatInboxId"].Value;
                    break;
                }
        }
        for (int i = _DataGLs.Count - 1; i >= 0; i--) _DataGLs[i].HandleData(_apiName, _data);
    }
    private void _HandleError(string _apiName, UnityWebRequest _aUWR)
    {
        string bodyError = _aUWR.downloadHandler != null ? _aUWR.downloadHandler.text : "";
        if (_DebugApiNames.Remove(_apiName))
        {
            Debug.Log("|   ) )=3 [APPLE_DEBUG] " + _apiName + " FAILED | code: " + _aUWR.responseCode + " | error: " + _aUWR.error + " | body: " + bodyError);
            return;
        }
        Debug.LogError("|   ) )=3 " + _apiName + " | result: " + _aUWR.result + " | code: " + _aUWR.responseCode + " | error: " + _aUWR.error + " | details: " + bodyError);
        switch (_apiName)
        {
            case DataSender.APPLE_NONCE:
                {
                    Debug.LogError("|   ) )=3 [APPLE_NONCE] error body: " + bodyError);
                    UIManager.INSTANCE.HideLoading();
                    break;
                }
            case DataSender.APPLE_IAP_REDEEM:
                {
                    Debug.LogError("|   ) )=3 [APPLE_IAP_REDEEM] error body: " + bodyError);
                    UIManager.INSTANCE.HideLoading();
                    Action<bool, string> cb = _OnAppleIapRedeemCallback;
                    _OnAppleIapRedeemCallback = null;
                    cb?.Invoke(false, bodyError);
                    break;
                }
            case DataSender.QUICK_PLAY:
            case DataSender.REGISTER:
            case DataSender.LOGIN:
            case DataSender.GOOGLE_LOGIN:
            case DataSender.REGISTER_QUICK_PLAY:
            case DataSender.LINK_GOOGLE_ACCOUNT:
            case DataSender.APPLE_LOGIN:
            case DataSender.LINK_APPLE_ACCOUNT:
                {
                    UIManager.Announce(JSON.Parse(bodyError)["message"].Value);
                    UIManager.INSTANCE.HideLoading();
                    break;
                }
            case DataSender.CLAIM_MAIL:
            case DataSender.DELETE_MAIL:
                {
                    UIManager.Announce(JSON.Parse(bodyError)["message"].Value);
                    break;
                }
            case DataSender.CLAIM_DEPOSIT:
                {
                    UIManager.Announce("Please recheck the transaction Id and try again later");
                    break;
                }
            case DataSender.WITHDRAW:
                {
                    UIManager.Announce(JSON.Parse(bodyError)["message"].Value);
                    DataSender.GetProfile();
                    break;
                }
            case DataSender.INSTALL:
                {
                    _TrySendInstall();
                    break;
                }
        }
        for (int i = _DataGLs.Count - 1; i >= 0; i--) _DataGLs[i].HandleError(_apiName, bodyError);
    }
    private void _TrySendInstall()
    {
        if (INSTANCE.CountTryInstallSent > 5) return;
        DataSender.SendInstall();
        INSTANCE.CountTryInstallSent++;
    }

    private void Awake()
    {
        if (INSTANCE == null) INSTANCE = this;
        else
        {
            Destroy(gameObject);
            return;
        }
        DontDestroyOnLoad(gameObject);
        _TrySendInstall();
    }
    private void Update()
    {
        if (_AppleAuthManager != null) _AppleAuthManager.Update();
    }
}
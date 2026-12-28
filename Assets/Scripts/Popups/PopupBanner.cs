using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class PopupBanner : BasePopup
{
    [SerializeField] private PagesSlider m_DataPS;
    [SerializeField] private Transform m_PfBannerTf;
    private readonly List<Sprite> _BannerSs = new(); // all downloaded banners that are not destroyed yet
    private Coroutine _ShowBannersC;

    public void Show(List<BannerInfo> _dataBIs)
    {
        if (_ShowBannersC != null) StopCoroutine(_ShowBannersC);
        _ShowBannersC = StartCoroutine(showBanners());

        IEnumerator showBanners()
        {
            int countDownloaded = 0;
            for (int i = 0; i < _dataBIs.Count; i++)
            {
                int idx = i;
                _ = Database.DB.DownloadBanners(_dataBIs[idx].ImageUrl, default, (aS) =>
                {
                    if (this == null)
                    {   // popup was closed while downloading
                        Database.DestroySprite(aS);
                        return;
                    }
                    countDownloaded++;
                    _dataBIs[idx].DownloadedS = aS;
                    if (aS != null) _BannerSs.Add(aS);
                });
            }
            WaitForSeconds bannersDownloadingCheckWFS = new(.5f);
            while (countDownloaded < _dataBIs.Count) yield return bannersDownloadingCheckWFS;
            _dataBIs.RemoveAll(x => x.DownloadedS == null); // skip failed banners
            if (_dataBIs.Count <= 0) yield break;

            List<Transform> bannerDataTfs = new();
            for (int i = 0; i < _dataBIs.Count; i++)
            {
                BannerInfo aBI = _dataBIs[i];
                Transform aTf = Instantiate(m_PfBannerTf);
                Image aImg = aTf.GetComponent<Image>();
                aImg.sprite = aBI.DownloadedS;
                aImg.SetNativeSize();
                Button aBtn = aTf.GetComponent<Button>();
                aBtn.onClick.RemoveAllListeners();
                aBtn.onClick.AddListener(() => UIManager.DoClickBase());
                if (aBI.TargetGameId > 0) aBtn.onClick.AddListener(() => DataSender.LaunchGame(aBI.TargetGameId + ""));
                else if (!string.IsNullOrEmpty(aBI.TargetUrl)) aBtn.onClick.AddListener(() => Application.OpenURL(aBI.TargetUrl));
                else
                {
                    string targetDestination = aBI.TargetDestination;
                    UnityAction onClickCb = targetDestination.ToLowerInvariant() switch
                    {
                        "deposit" => () => UIManager.INSTANCE.OpenPopupDeposit(),
                        "withdraw" => () => UIManager.INSTANCE.OpenPopupWithdraw(),
                        "support" => () => UIManager.INSTANCE.OpenPopupSupport(),
                        "mail" => () => UIManager.INSTANCE.OpenPopupMail(),
                        "cashback" => () => UIManager.INSTANCE.OpenPopupPayBack(),
                        "promotion" => () => UIManager.INSTANCE.OpenPopupPromotion(),
                        "referral" => () => UIManager.INSTANCE.OpenPopupReferral(),
                        _ => () => { Debug.LogError("|   ) )=3 top banner callback with destination of " + targetDestination + " was not registered"); }
                    };
                    aBtn.onClick.AddListener(onClickCb);
                }
                bannerDataTfs.Add(aTf);
            }
            yield return m_DataPS.Init(bannerDataTfs, new(true, true, true, true, true, true));
            if (_dataBIs.Count > 1) m_DataPS.RunAuto(3f, m_DataPS.DoClickRight);
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (Sprite aS in _BannerSs) Database.DestroySprite(aS);
        _BannerSs.Clear();
    }
}

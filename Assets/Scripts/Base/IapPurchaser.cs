using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

public class IapPurchaser
{
    private static IapPurchaser _INSTANCE;
    public static IapPurchaser INSTANCE
    {
        get
        {
            if (_INSTANCE == null) _INSTANCE = new();
            return _INSTANCE;
        }
    }
    private StoreController _StoreSC;
    private bool _IsConnecting, _IsReady;

    public void Initialize()
    {
        if (_IsConnecting || _IsReady) return;
        _IsConnecting = true;
        if (_StoreSC == null)
        {
            _StoreSC = UnityIAPServices.StoreController();
            _StoreSC.OnPurchasePending += _OnPurchasePending;
            _StoreSC.OnPurchaseConfirmed += _OnPurchaseConfirmed;
            _StoreSC.OnPurchaseFailed += _OnPurchaseFailed;
            _StoreSC.OnPurchaseDeferred += _OnPurchaseDeferred;
            _StoreSC.OnStoreConnected += _OnStoreConnected;
            _StoreSC.OnStoreDisconnected += _OnStoreDisconnected;
            _StoreSC.OnProductsFetched += _OnProductsFetched;
            _StoreSC.OnProductsFetchFailed += _OnProductsFetchFailed;
            _StoreSC.OnPurchasesFetched += _OnPurchasesFetched;
            _StoreSC.OnPurchasesFetchFailed += _OnPurchasesFetchFailed;
        }
        Debug.Log("|   ) )=3 IAP connecting");
        _StoreSC.Connect();
    }
    public void Purchase(GoogleIAP _dataGIAP)
    {
        if (!_IsReady || _StoreSC == null)
        {
            Initialize();
            UIManager.Announce("Store is not ready. Please try again.");
            return;
        }
        if (_StoreSC.GetProductById(_dataGIAP.ProductId) == null)
        {
            UIManager.Announce("This pack is unavailable.");
            return;
        }
        _StoreSC.PurchaseProduct(_dataGIAP.ProductId);
    }

    private void _OnStoreConnected()
    {
        List<ProductDefinition> dataPDs = new();
        foreach (GoogleIAP aGIAP in Database.DB.DataGIAPs) dataPDs.Add(new(aGIAP.ProductId, ProductType.Consumable));
        _StoreSC.FetchProducts(dataPDs);
    }
    private void _OnStoreDisconnected(StoreConnectionFailureDescription _infoSCFD)
    {
        _IsConnecting = false;
        _IsReady = false;
        Debug.LogError("|   ) )=3 IAP disconnected | " + _infoSCFD.Message);
    }
    private void _OnProductsFetched(List<Product> _dataPs)
    {
        _IsReady = true;
        _IsConnecting = false;
        Debug.Log("|   ) )=3 IAP products fetched | " + _dataPs.Count);
        _StoreSC.FetchPurchases();
    }
    private void _OnProductsFetchFailed(ProductFetchFailed _infoPFF)
    {
        _IsConnecting = false;
        _IsReady = false;
        Debug.LogError("|   ) )=3 IAP products fetch failed | " + _infoPFF.FailureReason);
    }
    private void _OnPurchasesFetched(Orders _dataOs) { }
    private void _OnPurchasesFetchFailed(PurchasesFetchFailureDescription _infoPFFD)
        => Debug.LogError("|   ) )=3 IAP purchases fetch failed | " + _infoPFFD.Message);
    private void _OnPurchasePending(PendingOrder _dataO)
    {
        Product product = _FirstProduct(_dataO);
        Debug.Log("|   ) )=3 IAP pending | " + (product != null ? product.definition.id : ""));
#if UNITY_IOS
        string jwsReceipt = _dataO.Info.Apple?.jwsRepresentation;
        Debug.Log("|   ) )=3 [APPLE_IAP] jwsRepresentation len: " + (jwsReceipt != null ? jwsReceipt.Length : 0));
        if (string.IsNullOrEmpty(jwsReceipt))
        {
            Debug.LogError("|   ) )=3 [APPLE_IAP] jwsRepresentation is null or empty");
            UIManager.Announce("Purchase verification failed!");
            return;
        }
        NetworkManager.INSTANCE.RedeemAppleIap(jwsReceipt, (isSuccess, response) =>
        {
            Debug.Log("|   ) )=3 [APPLE_IAP] redeem result | success: " + isSuccess + " | response: " + response);
            if (isSuccess) _StoreSC.ConfirmPurchase(_dataO);
            else UIManager.Announce("Purchase verification failed!");
        });
#else
        _StoreSC.ConfirmPurchase(_dataO);
#endif
    }
    private void _OnPurchaseConfirmed(Order _dataO)
    {
        if (_dataO is ConfirmedOrder) UIManager.Announce("Purchase successful");
        else if (_dataO is FailedOrder aFO) UIManager.Announce("Purchase failed. " + aFO.Details);
    }
    private void _OnPurchaseFailed(FailedOrder _dataFO)
    {
        if (_dataFO.FailureReason == PurchaseFailureReason.UserCancelled) return;
        UIManager.Announce("Purchase failed. " + _dataFO.Details);
    }
    private void _OnPurchaseDeferred(DeferredOrder _dataO) => UIManager.Announce("Purchase is waiting for approval");
    private Product _FirstProduct(Order _dataO) => _dataO.CartOrdered.Items().FirstOrDefault()?.Product;
}

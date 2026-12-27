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
#if UNITY_IOS
    private readonly Queue<PendingOrder> _RedeemPOs = new(); // paid, waiting to be sent to server 1 by 1
    private readonly List<PendingOrder> _FailedPOs = new(); // paid, but server has not accepted yet
    private readonly HashSet<string> _HandledTransactionIds = new();
    private bool _IsRedeeming;
#endif

    public void Initialize()
    {
#if UNITY_IOS
        _RetryFailedRedeems();
#endif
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
    public void Purchase(InAppPurchase _dataIAP)
    {
        if (!_IsReady || _StoreSC == null)
        {
            Initialize();
            UIManager.Announce("Store is not ready. Please try again.");
            return;
        }
        if (_StoreSC.GetProductById(_dataIAP.ProductId) == null)
        {
            UIManager.Announce("This pack is unavailable.");
            return;
        }
        _StoreSC.PurchaseProduct(_dataIAP.ProductId);
    }

    private void _OnStoreConnected()
    {
        List<ProductDefinition> dataPDs = new();
        foreach (InAppPurchase aIAP in Database.DB.DataIAPs) dataPDs.Add(new(aIAP.ProductId, ProductType.Consumable));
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
    {   // also called after _OnProductsFetched when only some products are missing, so do not change _IsReady here
        _IsConnecting = false;
        Debug.LogError("|   ) )=3 IAP products fetch failed | " + _infoPFF.FailureReason + " | " + string.Join(", ", _infoPFF.FailedFetchProducts.Select(x => x.id)));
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
        if (!_HandledTransactionIds.Add(_dataO.Info.TransactionID)) return; // store can send the same purchase again
        _RedeemPOs.Enqueue(_dataO);
        _RedeemNext();
#else
        _StoreSC.ConfirmPurchase(_dataO);
#endif
    }
#if UNITY_IOS
    private void _RetryFailedRedeems()
    {
        foreach (PendingOrder aPO in _FailedPOs) _RedeemPOs.Enqueue(aPO);
        _FailedPOs.Clear();
        _RedeemNext();
    }
    private void _RedeemNext()
    {   // NetworkManager keeps only 1 redeem callback, so never send the next one before the current one is done
        if (_IsRedeeming || _RedeemPOs.Count <= 0) return;
        _IsRedeeming = true;
        PendingOrder currentPO = _RedeemPOs.Dequeue();
        NetworkManager.INSTANCE.RedeemAppleIap(currentPO.Info.Apple.jwsRepresentation, (isSuccess, response) =>
        {
            Debug.Log("|   ) )=3 [APPLE_IAP] redeem result | success: " + isSuccess + " | response: " + response);
            _IsRedeeming = false;
            if (isSuccess) _StoreSC.ConfirmPurchase(currentPO);
            else _FailedPOs.Add(currentPO);
            if (_RedeemPOs.Count > 0) _RedeemNext();
            else if (_FailedPOs.Count > 0)
                UIManager.Announce("You have paid but your credits are not added yet. Please check your internet and open Deposit again.");
        });
    }
#endif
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

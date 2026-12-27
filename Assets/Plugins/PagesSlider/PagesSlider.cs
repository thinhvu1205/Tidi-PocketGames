using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PagesSlider : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private GameObject m_ButtonUp, m_ButtonDown, m_ButtonLeft, m_ButtonRight;
    [SerializeField] private RectTransform m_MaskRT, m_PagesRT, m_PfPageRT, m_TestRT, m_HorizontalDotsRT, m_VerticalDotsRT, m_PfDotRT;
    [SerializeField][Min(0.1f)] private float m_MovingDuration = 1f;
    [SerializeField] private float m_MinSwipeRequirementMultiplyFactor = .2f;
    private List<PageInfo> _DataPIs = new();
    private Vector2 _LastPosV2, _StartPosV2;
    private readonly UnityAction<PointerEventData> _EmptyCb = (x) => { };
    private UnityAction<PointerEventData> _OnBeginDragCb, _OnDragCb, _OnEndDragCb;
    private Coroutine _AutoC;
    private int _PageIdNow, _FirstPageId, _LastPageId;
    private bool _IsHorizontal, _IsLoop, _IsMovePage1by1, _IsMoving;

    #region Button
    public void DoClickUp() => _DoClickButtonArrow(_IsLoop ? _PageIdNow - 1 : Mathf.Max(_PageIdNow - 1, _FirstPageId), m_MovingDuration);
    public void DoClickDown() => _DoClickButtonArrow(_IsLoop ? _PageIdNow + 1 : Mathf.Min(_PageIdNow + 1, _LastPageId), m_MovingDuration);
    public void DoClickLeft() => _DoClickButtonArrow(_IsLoop ? _PageIdNow - 1 : Mathf.Max(_PageIdNow - 1, _FirstPageId), m_MovingDuration);
    public void DoClickRight() => _DoClickButtonArrow(_IsLoop ? _PageIdNow + 1 : Mathf.Min(_PageIdNow + 1, _LastPageId), m_MovingDuration);
    public void DoClickClose() => gameObject.SetActive(false);
    #endregion

    [ContextMenu("Demo Usage")]
    public void DemoUsage()
    {
        List<Transform> contentsTfs = new();
        List<Color> colorCs = new() { Color.white, Color.blue, Color.yellow, Color.red, Color.green };
        for (int i = 0; i < colorCs.Count; i++)
        {
            Transform aTf = Instantiate(m_TestRT);
            aTf.gameObject.SetActive(true);
            aTf.name = i.ToString();
            aTf.GetComponent<Image>().color = colorCs[i];
            contentsTfs.Add(aTf);
        }
        _ = Init(contentsTfs, new(true, true, true, true, true, true));
        RunAuto(3f, DoClickRight);
    }
    public async Awaitable Init(List<Transform> _contentTfs, PagesSliderProps _aPSP)
    {
        if (_contentTfs == null || _contentTfs.Count <= 0) return;
        _IsHorizontal = _aPSP.IsHorizontal;
        _IsLoop = _aPSP.IsLoop;
        _IsMovePage1by1 = _aPSP.IsMovePage1By1;
        bool hasOnly1Item = _contentTfs.Count == 1, canSwipeHorizontally = !hasOnly1Item && _IsHorizontal, canSwipeVertically = !hasOnly1Item && !_IsHorizontal;
        m_ButtonUp.SetActive(canSwipeVertically);
        m_ButtonDown.SetActive(canSwipeVertically);
        m_ButtonLeft.SetActive(canSwipeHorizontally);
        m_ButtonRight.SetActive(canSwipeHorizontally);
        int countClonesEachSide = 1;
        if (_aPSP.IsShow1Page) setSizesSameAsMaskSizes(m_PfPageRT);
        else countClonesEachSide =
            (int)MathF.Max(2, Mathf.FloorToInt(_IsHorizontal ? m_MaskRT.rect.width / m_PfPageRT.rect.width : m_MaskRT.rect.height / m_PfPageRT.rect.height));
        Transform firstContentTf = _contentTfs[0], lastContentTf = _contentTfs[^1];
        if (!hasOnly1Item && _aPSP.IsLoop)
        {
            List<Transform> cloneHeadTfs = new(), cloneTailTfs = new();
            for (int i = 0; i < countClonesEachSide; i++)
            {
                cloneHeadTfs.Add(_contentTfs[i]);
                cloneTailTfs.Add(_contentTfs[_contentTfs.Count - i - 1]);
            }
            foreach (Transform aTf in cloneHeadTfs) _contentTfs.Add(Instantiate(aTf));
            foreach (Transform aTf in cloneTailTfs) _contentTfs.Insert(0, Instantiate(aTf));
        }
        foreach (Transform pageTf in m_PagesRT)
        {
            foreach (Transform aTf in pageTf) Destroy(aTf.gameObject);
            pageTf.gameObject.SetActive(false);
        }
        foreach (Transform dotTf in m_HorizontalDotsRT) dotTf.gameObject.SetActive(false);
        foreach (Transform dotTf in m_VerticalDotsRT) dotTf.gameObject.SetActive(false);
        RectTransform firstPageRT = null, lastPageRT = null;
        for (int i = 0; i < _contentTfs.Count; i++)
        {
            Transform thisTf = _contentTfs[i];
            RectTransform pageRT = getFromPool(m_PagesRT, m_PfPageRT);
            pageRT.name = "item " + i;
            if (_aPSP.IsShow1Page) setSizesSameAsMaskSizes(pageRT);
            thisTf.SetParent(pageRT);
            thisTf.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            thisTf.localScale = Vector3.one;
            if (thisTf == firstContentTf)
            {
                firstPageRT = pageRT;
                _FirstPageId = i;
            }
            if (thisTf == lastContentTf)
            {
                lastPageRT = pageRT;
                _LastPageId = i;
            }
        }
        if (m_PagesRT.TryGetComponent(out HorizontalOrVerticalLayoutGroup aHOVLG)) Destroy(aHOVLG);
        m_PagesRT.localPosition = Vector3.zero;
        await Awaitable.NextFrameAsync();

        aHOVLG = _IsHorizontal ? m_PagesRT.gameObject.AddComponent<HorizontalLayoutGroup>() : m_PagesRT.gameObject.AddComponent<VerticalLayoutGroup>();
        if (_IsHorizontal) aHOVLG.childAlignment = _aPSP.IsFromTopOrLeft ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
        else aHOVLG.childAlignment = _aPSP.IsFromTopOrLeft ? TextAnchor.UpperCenter : TextAnchor.LowerCenter;
        aHOVLG.childControlWidth = false;
        aHOVLG.childControlHeight = false;
        aHOVLG.childForceExpandWidth = false;
        aHOVLG.childForceExpandHeight = false;
        foreach (Transform aTf in _contentTfs) aTf.gameObject.SetActive(false);
        _DataPIs.Clear();
        await Awaitable.NextFrameAsync();

        Vector3 focusV3 = getPageLocalPosToMask((_aPSP.IsFromTopOrLeft ? firstPageRT : lastPageRT).position);
        RectTransform dotsRT = _IsHorizontal ? m_HorizontalDotsRT : m_VerticalDotsRT;
        for (int i = 0; i < _contentTfs.Count; i++)
        {
            PageInfo aPI = new() { Id = i, LocalPosToMaskV3 = getPageLocalPosToMask(_contentTfs[i].parent.position) };
            if (i >= _FirstPageId && i <= _LastPageId) aPI.DotRT = getFromPool(dotsRT, m_PfDotRT);
            if (aPI.DotRT != null)
            {
                aPI.DotActiveRT = aPI.DotRT.GetChild(0).GetComponent<RectTransform>();
                aPI.DotActiveRT.gameObject.SetActive(false);
            }
            _DataPIs.Add(aPI);
            if (aPI.LocalPosToMaskV3 == focusV3) _MoveToPage(i);
        }
        await Awaitable.NextFrameAsync();
        bool isDraggable = _aPSP.IsAllowSwipe && _DataPIs.Count > 1;
        _OnBeginDragCb = isDraggable ? onBeginDrag : _EmptyCb;
        _OnDragCb = isDraggable ? onDrag : _EmptyCb;
        _OnEndDragCb = isDraggable ? onEndDrag : _EmptyCb;
        foreach (Transform aTf in _contentTfs) aTf.gameObject.SetActive(true);
        /////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        RectTransform getFromPool(RectTransform _parentRT, RectTransform _templateRT)
        {
            RectTransform returnedRT = null;
            foreach (RectTransform aRT in _parentRT) if (!aRT.gameObject.activeSelf) { returnedRT = aRT; break; }
            if (returnedRT == null) returnedRT = Instantiate(_templateRT, _parentRT);
            returnedRT.SetAsLastSibling();
            returnedRT.gameObject.SetActive(true);
            return returnedRT;
        }
        Vector3 getPageLocalPosToMask(Vector3 _aV3) => m_PagesRT.localPosition - m_MaskRT.InverseTransformPoint(_aV3);
        void setSizesSameAsMaskSizes(RectTransform _aRT)
        {
            _aRT.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, m_MaskRT.rect.width);
            _aRT.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, m_MaskRT.rect.height);
        }
        void onBeginDrag(PointerEventData _dataPED)
        {
            _IsMoving = true;
            m_PagesRT.DOComplete();
            _LastPosV2 = _dataPED.position;
            _StartPosV2 = m_PagesRT.localPosition;
        }
        void onDrag(PointerEventData _dataPED)
        {
            Vector2 magnitudeV2 = _dataPED.position - _LastPosV2, newLocalPosV2;
            _LastPosV2 = _dataPED.position;
            int lastId, nextId;
            if (_IsHorizontal)
            {
                float newX = m_PagesRT.localPosition.x + magnitudeV2.x;
                if (_IsMovePage1by1)
                {
                    if (_IsLoop)
                    {
                        lastId = Mathf.Max(_PageIdNow, _FirstPageId) - 1;
                        nextId = Mathf.Min(_PageIdNow, _LastPageId) + 1;
                    }
                    else
                    {
                        lastId = Mathf.Max(_PageIdNow - 1, _FirstPageId);
                        nextId = Mathf.Min(_PageIdNow + 1, _LastPageId);
                    }
                    float lastX = _DataPIs[lastId].LocalPosToMaskV3.x, nextX = _DataPIs[nextId].LocalPosToMaskV3.x;
                    newLocalPosV2 = new(Mathf.Clamp(newX, Mathf.Min(lastX, nextX), Mathf.Max(lastX, nextX)), m_PagesRT.localPosition.y);
                }
                else
                {
                    if (_IsLoop)
                    {
                        Vector3 toFirstPageV3 = m_PagesRT.localPosition - _DataPIs[_FirstPageId].LocalPosToMaskV3,
                            toLastPageV3 = m_PagesRT.localPosition - _DataPIs[_LastPageId].LocalPosToMaskV3;
                        if (toFirstPageV3.x > 0 && magnitudeV2.x > 0) newLocalPosV2 = _DataPIs[_LastPageId + 1].LocalPosToMaskV3 + toFirstPageV3;
                        else if (toLastPageV3.x < 0 && magnitudeV2.x < 0) newLocalPosV2 = _DataPIs[_FirstPageId - 1].LocalPosToMaskV3 - toLastPageV3;
                        else newLocalPosV2 = new(newX, m_PagesRT.localPosition.y);
                    }
                    else newLocalPosV2 = new(newX, m_PagesRT.localPosition.y);
                }
            }
            else
            {
                float newY = m_PagesRT.localPosition.y + magnitudeV2.y;
                if (_IsMovePage1by1)
                {
                    if (_IsLoop)
                    {
                        lastId = Mathf.Max(_PageIdNow, _FirstPageId) - 1;
                        nextId = Mathf.Min(_PageIdNow, _LastPageId) + 1;
                    }
                    else
                    {
                        lastId = Mathf.Max(_PageIdNow - 1, _FirstPageId);
                        nextId = Mathf.Min(_PageIdNow + 1, _LastPageId);
                    }
                    float lastY = _DataPIs[lastId].LocalPosToMaskV3.y, nextY = _DataPIs[nextId].LocalPosToMaskV3.y;
                    newLocalPosV2 = new(m_PagesRT.localPosition.x, Mathf.Clamp(newY, Mathf.Min(lastY, nextY), Mathf.Max(lastY, nextY)));
                }
                else
                {
                    if (_IsLoop)
                    {
                        Vector3 toFirstPageV3 = m_PagesRT.localPosition - _DataPIs[_FirstPageId].LocalPosToMaskV3,
                            toLastPageV3 = m_PagesRT.localPosition - _DataPIs[_LastPageId].LocalPosToMaskV3;
                        if (toFirstPageV3.y < 0 && magnitudeV2.y < 0) newLocalPosV2 = _DataPIs[_LastPageId + 1].LocalPosToMaskV3 + toFirstPageV3;
                        else if (toLastPageV3.y > 0 && magnitudeV2.y > 0) newLocalPosV2 = _DataPIs[_FirstPageId - 1].LocalPosToMaskV3 - toLastPageV3;
                        else newLocalPosV2 = new(m_PagesRT.localPosition.x, newY);
                    }
                    else newLocalPosV2 = new(m_PagesRT.localPosition.x, newY);
                }
            }
            m_PagesRT.localPosition = newLocalPosV2;
        }
        void onEndDrag(PointerEventData _dataPED)
        {
            Vector2 distanceV2 = (Vector2)m_PagesRT.localPosition - _StartPosV2;
            if (_IsHorizontal)
            {
                float distance = Mathf.Abs(distanceV2.x), requirement = m_MinSwipeRequirementMultiplyFactor * m_PfPageRT.rect.width;
                if (distance < requirement) _MoveToPage(_PageIdNow, m_MovingDuration);
                else
                {
                    if (_IsMovePage1by1)
                    {
                        bool toRight = distanceV2.x <= 0;
                        if (_IsLoop) _MoveToPage(toRight ? _PageIdNow + 1 : _PageIdNow - 1, m_MovingDuration);
                        else _MoveToPage(toRight ? Mathf.Min(_PageIdNow + 1, _LastPageId) : Mathf.Max(_PageIdNow - 1, _FirstPageId), m_MovingDuration);
                    }
                    else
                    {
                        int nearestPageId = 0;
                        float distanceToNearestPage = float.MaxValue;
                        foreach (PageInfo aPI in _DataPIs)
                        {
                            float aDistance = Mathf.Abs(m_PagesRT.localPosition.x - aPI.LocalPosToMaskV3.x);
                            if (aDistance >= distanceToNearestPage) continue;
                            distanceToNearestPage = aDistance;
                            nearestPageId = aPI.Id;
                        }
                        if (_IsLoop) _MoveToPage(nearestPageId, m_MovingDuration);
                        else _MoveToPage(Mathf.Clamp(nearestPageId, _FirstPageId, _LastPageId), m_MovingDuration);
                    }
                }
            }
            else
            {
                float distance = Mathf.Abs(distanceV2.y), requirement = m_MinSwipeRequirementMultiplyFactor * m_PfPageRT.rect.height;
                if (distance < requirement) _MoveToPage(_PageIdNow, m_MovingDuration);
                else
                {
                    if (_IsMovePage1by1)
                    {
                        bool toBottom = distanceV2.y >= 0;
                        if (_IsLoop) _MoveToPage(toBottom ? _PageIdNow + 1 : _PageIdNow - 1, m_MovingDuration);
                        else _MoveToPage(toBottom ? Mathf.Min(_PageIdNow + 1, _LastPageId) : Mathf.Max(_PageIdNow - 1, _FirstPageId), m_MovingDuration);
                    }
                    else
                    {
                        int nearestPageId = 0;
                        float distanceToNearestPage = float.MaxValue;
                        foreach (PageInfo aPI in _DataPIs)
                        {
                            float aDistance = Mathf.Abs(m_PagesRT.localPosition.y - aPI.LocalPosToMaskV3.y);
                            if (aDistance >= distanceToNearestPage) continue;
                            distanceToNearestPage = aDistance;
                            nearestPageId = aPI.Id;
                        }
                        if (_IsLoop) _MoveToPage(nearestPageId, m_MovingDuration);
                        else _MoveToPage(Mathf.Clamp(nearestPageId, _FirstPageId, _LastPageId), m_MovingDuration);
                    }
                }
            }
        }
    }
    public void RunAuto(float _timeAuto, UnityAction _autoUA)
    {
        if (_AutoC != null) StopCoroutine(_AutoC);
        if (_autoUA == null) return;
        WaitForSeconds autoWFS = new(_timeAuto);
        _AutoC = StartCoroutine(auto());

        IEnumerator auto()
        {
            while (true)
            {
                yield return autoWFS;
                if (!_IsMoving) _autoUA.Invoke();
            }
        }
    }
    public void OnBeginDrag(PointerEventData _dataPED) => _OnBeginDragCb(_dataPED);
    public void OnDrag(PointerEventData _dataPED) => _OnDragCb(_dataPED);
    public void OnEndDrag(PointerEventData _dataPED) => _OnEndDragCb(_dataPED);

    private void _MoveToPage(int _id, float _duration = 0)
    {
        _IsMoving = true;
        m_PagesRT.DOLocalMove(_DataPIs[_id].LocalPosToMaskV3, _duration).SetEase(Ease.OutCirc).OnComplete(() =>
        {
            _PageIdNow = _id;
            if (_IsLoop)
            {
                if (_id < _FirstPageId) _PageIdNow = _LastPageId - (_FirstPageId - 1 - _id);
                else if (_id > _LastPageId) _PageIdNow = _FirstPageId + (_id - _LastPageId - 1);
                m_PagesRT.localPosition = _DataPIs[_PageIdNow].LocalPosToMaskV3;
            }
            foreach (PageInfo aPI in _DataPIs) if (aPI.DotActiveRT != null) aPI.DotActiveRT.gameObject.SetActive(aPI.Id == _PageIdNow);
            _IsMoving = false;
        });
    }
    private void _DoClickButtonArrow(int _id, float _duration)
    {
        if (_IsMoving) return;
        m_PagesRT.DOComplete();
        _MoveToPage(_id, _duration);
    }

    private class PageInfo
    {
        public RectTransform DotRT, DotActiveRT;
        public Vector3 LocalPosToMaskV3;
        public int Id;
    }
    public class PagesSliderProps
    {
        public bool IsHorizontal, IsFromTopOrLeft, IsShow1Page, IsLoop, IsMovePage1By1, IsAllowSwipe;
        public PagesSliderProps(bool _isHorizontal, bool _isFromTopOrLeft, bool _isShow1Page, bool _isLoop, bool _isMovePage1By1, bool _isAllowSwipe)
        {
            IsHorizontal = _isHorizontal;
            IsFromTopOrLeft = _isFromTopOrLeft;
            IsShow1Page = _isShow1Page;
            IsLoop = _isLoop;
            IsMovePage1By1 = _isMovePage1By1;
            IsAllowSwipe = _isAllowSwipe;
        }
    }
}
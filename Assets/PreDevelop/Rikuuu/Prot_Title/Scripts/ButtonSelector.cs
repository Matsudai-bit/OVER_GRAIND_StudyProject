using DG.Tweening;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class ButtonSelector : MonoBehaviour
{
    enum CursorMoveType
    {
        NONE = 0,

        INSTANT,    // 即移動
        SMOOTH,     // 滑らかに移動
    }

    enum MoveAxis
    {
        NONE = 0,

        X,  // X軸のみ        
        Y,  // Y軸のみ
        XY  // X軸とY軸
    }

    [Serializable]
    class CursorData
    {
        // カーソルオブジェクト
        [SerializeField]
        public UnityEngine.UI.Image Cursor;
        // カーソルの移動軸
        [SerializeField]
        public MoveAxis CursorMoveAxis;

        // カーソル移動させる場合に呼び出す関数
        [SerializeField]
        public UnityEngine.Events.UnityEvent MoveAction;
        // 停止用のイベント
        [SerializeField]
        public UnityEngine.Events.UnityEvent StopMoveAction;

        // 実行中の移動Tween（Inspectorには出さない）
        [NonSerialized] public Tween MoveTween;
    }

    // 上下判定のしきい値
    private const float NAVIGATE_THRESHOLD = 0.75f;

    // ボタン
    [SerializeField]
    private SelectButton[] m_buttons;

    [Header("共通処理")]
    // カーソルが合わさったときに実行する関数
    [SerializeField]
    private UnityEngine.Events.UnityEvent m_onCursorAction;
    // カーソルが離れたときに実行する関数
    [SerializeField]
    private UnityEngine.Events.UnityEvent m_onCursorExitAction;
    // クリックされたときに実行する関数
    [SerializeField]
    private UnityEngine.Events.UnityEvent m_onClickAction;
    // クリックが離れたときに実行する関数
    [SerializeField]
    private UnityEngine.Events.UnityEvent m_onClickExitAction;

    [Header("関数呼び出しに関する処理")]
    [Tooltip("開始時に共通処理の関数を呼ぶかどうか")]
    [SerializeField]
    private bool m_isInvokeOnStart = false;
    [Tooltip("開始時、カーソル解除時の関数をボタンの数だけ呼ぶかどうか")]
    [SerializeField]
    private bool m_isCallCursorExitForAllButtons = false;

    [Header("カーソル")]
    // カーソルデータ
    [SerializeField]
    private CursorData[] m_cursorData;
    // カーソルの動き方
    [SerializeField]
    private CursorMoveType m_cursorMoveType = CursorMoveType.INSTANT;

    // 滑らかに移動するときの速度
    [SerializeField]
    private float m_cursorMoveSpeed = 1000f;
    // 滑らかに移動するときの最大の所要時間
    [SerializeField]
    private float m_cursorMaxMoveTime = 0.15f;

    //// カーソルオブジェクト
    //[SerializeField]
    //private UnityEngine.UI.Image m_cursor;
    //// カーソルの移動軸
    //[SerializeField]
    //private MoveAxis m_cursorMoveAxis = MoveAxis.XY;

    //// カーソル移動させる場合に呼び出す関数
    //[SerializeField]
    //private UnityEngine.Events.UnityEvent<UnityEngine.UI.Image, Vector3> m_moveAction = null;
    //// 停止用のイベント
    //[SerializeField]
    //private UnityEngine.Events.UnityEvent<UnityEngine.UI.Image> m_stopMoveAction = null;

    [Header("動作設定")]
    // ロック時にカーソルの座標を初期位置へ戻すかどうか
    [SerializeField] private bool m_resetCursorPositionOnLock = false;

    // 開始時にロック状態にするかどうか
    [SerializeField]
    private bool m_lockOnStart = false;

    // 上下移動するかどうか
    [SerializeField]
    private bool m_isVerticalNavigation = true;

    // カーソルのアニメーションのロック
    [SerializeField]
    private bool m_isLockedCursorAnimation = false;

    [Header("入力判定関連")]
    // 上キーが押される判定
    [SerializeField]
    private InputActionReference m_navigateActionRef;
    // 決定キーが押される判定
    [SerializeField]
    private InputActionReference m_enterActionRef;

    // 前フレームからのスティック移動距離
    private Vector2 m_previousNav = Vector2.zero;

    // カーソルがロックされているかどうか
    private bool m_isLockCursor = false;

    // カーソルが指しているボタン番号
    private int m_selectButtonNumber = 0;
    // 前回カーソルを動かした対象のボタン番号
    private int m_lastMoveTarget = -1;

    // 初期化を行ったかどうか
    private bool m_initialized = false;
    // ロックが解除されたフレーム
    private int m_unlockFrame = -1;

    private void OnEnable()
    {
        // 先に null チェックを行う
        if (m_navigateActionRef == null)
        {
            Debug.LogWarning($"{gameObject.name}: m_navigateActionRef が設定されていません。", this);
            return;
        }
        if (m_enterActionRef == null)
        {
            Debug.LogWarning($"{gameObject.name}: m_enterActionRef が設定されていません。", this);
            return;
        }

        // 初回の有効化時だけ初期ロック状態を反映（2回目以降は状態を保持）
        if (!m_initialized)
        {
            m_isLockCursor = m_lockOnStart;
            m_initialized = true;
        }

        m_navigateActionRef.action.Enable();
        m_enterActionRef.action.Enable();

        // 押されっぱなしの入力を新規入力と誤判定しないよう、現在値で初期化
        m_previousNav = m_navigateActionRef.action.ReadValue<Vector2>();
    }

    private void OnDisable()
    {

    }

    private void Start()
    {
        if (m_buttons == null || m_buttons.Length == 0)
        {
            return;
        }

        // 共通の Exit を1回だけ呼ぶ場合
        if (m_isInvokeOnStart && !m_isCallCursorExitForAllButtons)
        {
            m_onCursorExitAction?.Invoke();
        }

        for (int i = 0; i < m_buttons.Length; i++)
        {
            // ボタンの数だけ呼ぶ場合
            if (m_isInvokeOnStart && m_isCallCursorExitForAllButtons)
            {
                m_onCursorExitAction?.Invoke();
            }

            // 選択していない状態にする
            m_buttons[i].OnCursorExit();
        }

        // 選択中のボタンだけ OnCursor を呼ぶ
        if (m_isInvokeOnStart)
        {
            m_onCursorAction?.Invoke();
        }
        m_buttons[m_selectButtonNumber].OnCursor();
    }

    private void Update()
    {
        if (wasPressedNavigate())
        {
            Debug.Log($"[Nav] locked={m_isLockCursor} frame={Time.frameCount}");
        }

        if (m_navigateActionRef == null || m_buttons == null || m_buttons.Length == 0)
        {
            return;
        }

        // 入力方向
        Vector2 nav = m_navigateActionRef.action.ReadValue<Vector2>();

        // 現在・前フレームの「進行方向の軸」の値を取得
        float current = GetAxisValue(nav);
        float previous = GetAxisValue(m_previousNav);

        // 移動キーが押された瞬間 && カーソルが固定されていなかったら
        if (wasPressedNavigate() && !m_isLockCursor)
        {
            // 共通の Exit 関数を呼ぶ(1回の移動につき1回)
            m_onCursorExitAction?.Invoke();

            // カーソルを離れるときの関数を実行する
            m_buttons[m_selectButtonNumber].OnCursorExit();

            // 上(縦) / 左(横) 方向に押されたら → 前のボタンへ
            // 縦: 上キーが +、横: 左キーが -  なので符号を揃える
            float forward = m_isVerticalNavigation ? current : -current;
            float forwardPrev = m_isVerticalNavigation ? previous : -previous;

            if (forward > NAVIGATE_THRESHOLD && forwardPrev <= NAVIGATE_THRESHOLD)
            {
                m_selectButtonNumber--;
                Debug.Log(m_isVerticalNavigation ? "MoveUP" : "MoveLEFT");
            }
            // 下(縦) / 右(横) 方向に押されたら → 次のボタンへ
            if (forward < -NAVIGATE_THRESHOLD && forwardPrev >= -NAVIGATE_THRESHOLD)
            {
                m_selectButtonNumber++;
                Debug.Log(m_isVerticalNavigation ? "MoveDOWN" : "MoveRIGHT");
            }

            // 範囲内に収める
            Clamp();

            // 共通の Cursor 関数を呼ぶ
            m_onCursorAction?.Invoke();
            // カーソルが乗ったときの処理を呼ぶ
            m_buttons[m_selectButtonNumber].OnCursor();
        }

        // 選択されているボタンが変わったか
        bool isTargetChanged = (m_lastMoveTarget != m_selectButtonNumber);

        // カーソルの座標更新
        foreach (CursorData cursorData in m_cursorData)
        {
            if (cursorData.Cursor != null && !m_isLockedCursorAnimation)
            {
                // 現在のRectTransform
                Transform cursorTransform =
                    cursorData.Cursor.transform;

                // 目標座標
                Vector2 targetPosition =
                    GetButtonCenter(m_selectButtonNumber);

                // 選択された移動軸方向にのみ移動する
                switch (cursorData.CursorMoveAxis)
                {
                    case MoveAxis.X:
                        targetPosition.y = cursorData.Cursor.transform.position.y;
                        break;

                    case MoveAxis.Y:
                        targetPosition.x = cursorData.Cursor.transform.position.x;
                        break;

                    case MoveAxis.XY:
                        break;

                    default:
                        continue;
                }

                // 選択された移動方法で移動する
                switch (m_cursorMoveType)
                {
                    case CursorMoveType.INSTANT:
                        cursorTransform.position = targetPosition;
                        break;

                    case CursorMoveType.SMOOTH:
                        if (isTargetChanged)
                        {
                            cursorData.MoveTween?.Kill();
                            cursorData.MoveTween = CreateMoveTween(
                                cursorTransform,
                                cursorData.CursorMoveAxis,
                                targetPosition);
                        }
                        break;
                }

                // 揺れのアニメーションを開始する
                if (m_cursorMoveType == CursorMoveType.INSTANT ||
                    isTargetChanged)
                {
                    cursorData.MoveAction?.Invoke();
                }
            }
        }

        // カーソルがロックされていない場合
        if (!m_isLockCursor)
        {
            bool justUnlocked = (m_unlockFrame == Time.frameCount);
            // 決定ボタンが押されたら
            if (!justUnlocked && m_enterActionRef != null && m_enterActionRef.action.WasPressedThisFrame())
            {
                // 押されたときの共通処理を実行する
                m_onClickAction?.Invoke();

                // キーが押されたときの処理を実行する
                m_buttons[m_selectButtonNumber].OnClick();
            }
            // 決定ボタンが離されたら
            if (!justUnlocked && m_enterActionRef != null && m_enterActionRef.action.WasReleasedThisFrame())
            {
                // 離されたときの共通処理を実行する
                m_onClickExitAction?.Invoke();

                // キーが離されたときの処理を実行する
                m_buttons[m_selectButtonNumber].OnClickExit();
            }
        }

        // 前回選択したボタン番号の更新
        if (!m_isLockedCursorAnimation)
        {
            m_lastMoveTarget = m_selectButtonNumber;
        }
        // 今フレームの値を保存し、次フレームの比較に使う
        m_previousNav = nav;
    }

    // ----------------------------------------------------------------------

    // カーソルのリセット
    public void ResetCursor()
    {
        Debug.LogWarning($"[ButtonSelector] ResetCursor {name} index={m_selectButtonNumber}");

        // 共通の Exit 関数を呼ぶ
        m_onCursorExitAction?.Invoke();
        // 選択していない状態にする
        m_buttons[m_selectButtonNumber].OnCursorExit();

        // 選択されているカーソル番号をリセット
        m_selectButtonNumber = 0;

        // 共通の Cursor 関数を呼ぶ
        m_onCursorAction?.Invoke();
        // 選択している状態にする
        m_buttons[m_selectButtonNumber].OnCursor();

        Debug.LogWarning($"[ButtonSelector] ResetCursorEnd {name} index={m_selectButtonNumber}");
    }

    // カーソルを0番目のボタン位置へ即座に移動する
    public void SnapCursorToFirst()
    {
        if (m_buttons == null || m_buttons.Length == 0)
        {
            return;
        }

        Vector3 target = GetButtonCenter(0);

        foreach (CursorData cursorData in m_cursorData)
        {
            if (cursorData.Cursor == null)
            {
                continue;
            }

            // 移動中のTweenが残っていると上書きされるので止める
            cursorData.MoveTween?.Kill();

            Transform cursorTransform = cursorData.Cursor.transform;
            Vector3 pos = cursorTransform.position;

            switch (cursorData.CursorMoveAxis)
            {
                case MoveAxis.X:
                    pos.x = target.x;
                    break;
                case MoveAxis.Y:
                    pos.y = target.y;
                    break;
                case MoveAxis.XY:
                    pos.x = target.x;
                    pos.y = target.y;
                    break;
                default:
                    continue;
            }

            cursorTransform.position = pos;
        }

        m_selectButtonNumber = 0;
        // 次の Update で「ボタンが変わった」と判定されて再Tweenされるのを防ぐ
        m_lastMoveTarget = 0;
    }

    // カーソルのロック
    public void LockCursor()
    {
        m_isLockCursor = true;

        // カーソルが外れたので、座標を初期位置に戻す
        if (m_resetCursorPositionOnLock)
        {
            ResetCursorPosition();
        }
    }

    public bool IsLockCursor => m_isLockCursor;

    // カーソルのロックを解除する
    public void UnLockCursor()
    {
        m_isLockCursor = false;
        m_unlockFrame = Time.frameCount;   // 解除したフレームを記録

        if (isActiveAndEnabled && m_buttons != null && m_buttons.Length > 0)
        {
            m_onCursorAction?.Invoke();
            m_buttons[m_selectButtonNumber].OnCursor();
        }

        Debug.Log("UnLockCursor");
    }

    public void LockCursorAnimation()
    {
        m_isLockedCursorAnimation = true;

        foreach (CursorData cursorData in m_cursorData)
        {
            if (cursorData.Cursor != null)
            {
                // 移動アニメーションを停止させる
                cursorData.StopMoveAction?.Invoke();
            }
        }
    }

    public void UnLockCursorAnimation()
    {
        m_isLockedCursorAnimation = false;
    }

    // ----------------------------------------------------------------------

    // ナビゲーションキー(縦なら上下、横なら左右)が押された瞬間か
    private bool wasPressedNavigate()
    {
        Vector2 nav = m_navigateActionRef.action.ReadValue<Vector2>();

        float current = GetAxisValue(nav);
        float previous = GetAxisValue(m_previousNav);

        return (current > NAVIGATE_THRESHOLD && previous <= NAVIGATE_THRESHOLD) ||
               (current < -NAVIGATE_THRESHOLD && previous >= -NAVIGATE_THRESHOLD);
    }

    // カーソル番号を範囲内に収める
    private void Clamp()
    {
        // 0以下の場合
        if (m_selectButtonNumber < 0)
        {
            m_selectButtonNumber += m_buttons.Length;
        }

        // 0～ボタン配列の最大値の間の値にする
        m_selectButtonNumber %= m_buttons.Length;
    }

    // 現在の方向設定に応じた軸の値を返す(縦: y / 横: x)
    private float GetAxisValue(Vector2 v)
    {
        return m_isVerticalNavigation ? v.y : v.x;
    }

    // カーソルの座標を初期位置に戻す
    private void ResetCursorPosition()
    {
        foreach (CursorData cursorData in m_cursorData)
        {
            if (cursorData.Cursor != null)
            {
                // アニメーションを停止させる
                cursorData.StopMoveAction?.Invoke();
            }
        }

        // 今選択されているボタンの見た目を解除してから番号を戻す
        m_buttons[m_selectButtonNumber].OnCursorExit();
        m_selectButtonNumber = 0;
    }

    // ボタンの見た目上の中心(ワールド座標)を返す
    private Vector3 GetButtonCenter(int index)
    {
        RectTransform rect = m_buttons[index].transform as RectTransform;
        if (rect == null)
        {
            return m_buttons[index].transform.position;
        }
        return rect.TransformPoint(rect.rect.center);
    }

    // 移動軸に合わせてTweenを作る
    private Tween CreateMoveTween(Transform cursorTransform, MoveAxis axis, Vector3 target)
    {
        float distance = GetMoveDistance(cursorTransform.position, axis, target);
        // 距離から所要時間を求めて、最大時間を超えないようにする
        float duration = Mathf.Min(distance / m_cursorMoveSpeed, m_cursorMaxMoveTime);

        Tween tween;
        switch (axis)
        {
            case MoveAxis.X:
                tween = cursorTransform.DOMoveX(target.x, duration);
                break;

            case MoveAxis.Y:
                tween = cursorTransform.DOMoveY(target.y, duration);
                break;

            default:
                tween = cursorTransform.DOMove(target, duration);
                break;
        }

        return tween.SetEase(Ease.OutQuad);
    }

    // 移動軸に合わせた移動距離を返す
    private float GetMoveDistance(Vector3 current, MoveAxis axis, Vector3 target)
    {
        switch (axis)
        {
            case MoveAxis.X:
                return Mathf.Abs(target.x - current.x);

            case MoveAxis.Y:
                return Mathf.Abs(target.y - current.y);

            default:
                return Vector3.Distance(current, target);
        }
    }
}
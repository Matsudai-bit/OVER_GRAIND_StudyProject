using UnityEngine;

/// <summary>
/// Player StateからActionID単位で音声を再生・停止する共通処理です。
///
/// State名とActionIDを1対1に固定せず、
/// 同じActionIDを複数Stateから操作できるようにします。
/// </summary>
public static class PlayerAudioActionUtility
{
    // PlayerAudioActionIDをそのまま再生チャンネルとして使用します。
    // 同じAudioSequentialAssetを複数ActionIDへ登録した場合でも、
    // Action単位で停止対象を識別できます。
    private static int GetChannel(
        PlayerAudioActionID actionID)
    {
        return (int)actionID;
    }

    /// <summary>
    /// ActionIDに対応するシーケンス音声を再生します。
    /// すでに同じActionIDの音声が再生中なら再生成しません。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="actionID">再生する行動ID。</param>
    /// <returns>
    /// true：再生中、または再生を開始しました。
    /// false：必要なAssetまたはControllerがありません。
    /// </returns>
    public static bool PlaySequential(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID actionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                actionID,
                out AudioSequentialAsset audioAsset))
        {
            return false;
        }

        int channel =
            GetChannel(
                actionID);

        if (owner.AudioSequentialController.IsPlaying(
                audioAsset,
                channel))
        {
            return true;
        }

        return owner.AudioSequentialController.Play(
                   audioAsset,
                   channel) != null;
    }

    /// <summary>
    /// ActionIDに対応するシーケンス音声が現在有効か確認します。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="actionID">確認する行動ID。</param>
    /// <returns>
    /// true：対象の音声が現在有効です。
    /// false：未再生、終了済み、または必要な設定がありません。
    /// </returns>
    public static bool IsSequentialPlaying(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID actionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                actionID,
                out AudioSequentialAsset audioAsset))
        {
            return false;
        }

        return owner.AudioSequentialController.IsPlaying(
            audioAsset,
            GetChannel(
                actionID));
    }

    /// <summary>
    /// ActionIDに対応するシーケンス音声を、
    /// STARTを飛ばしてLOOP段階から再生します。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="actionID">再生する行動ID。</param>
    /// <returns>
    /// true：再生中、またはLOOPから再生を開始しました。
    /// false：必要なAssetまたはControllerがありません。
    /// </returns>
    public static bool PlaySequentialFromLoop(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID actionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                actionID,
                out AudioSequentialAsset audioAsset))
        {
            return false;
        }

        int channel =
            GetChannel(
                actionID);

        if (owner.AudioSequentialController.IsPlaying(
                audioAsset,
                channel))
        {
            return true;
        }

        return owner.AudioSequentialController
                   .PlayFromLoop(
                       audioAsset,
                       channel) != null;
    }

    /// <summary>
    /// ActionID間で、遷移先を通常のSTART段階から開始して
    /// 直接クロスフェードします。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="fromActionID">遷移元ActionID。</param>
    /// <param name="toActionID">遷移先ActionID。</param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：必要なAssetまたは再生中音声がありません。
    /// </returns>
    public static bool CrossFadeSequential(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID fromActionID,
        PlayerAudioActionID toActionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                fromActionID,
                out AudioSequentialAsset fromAsset) ||
            !owner.TryGetAudioSequentialAsset(
                toActionID,
                out AudioSequentialAsset toAsset))
        {
            return false;
        }

        return owner.AudioSequentialController
            .CrossFadeToStart(
                fromAsset,
                GetChannel(
                    fromActionID),
                toAsset,
                GetChannel(
                    toActionID),
                fromAsset.SequenceCrossfadeSeconds);
    }

    /// <summary>
    /// ActionID間で、遷移先のSTARTを飛ばしてLOOPへ
    /// 直接クロスフェードします。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="fromActionID">遷移元ActionID。</param>
    /// <param name="toActionID">遷移先ActionID。</param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：必要なAssetまたは再生中音声がありません。
    /// </returns>
    public static bool CrossFadeSequentialToLoop(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID fromActionID,
        PlayerAudioActionID toActionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                fromActionID,
                out AudioSequentialAsset fromAsset) ||
            !owner.TryGetAudioSequentialAsset(
                toActionID,
                out AudioSequentialAsset toAsset))
        {
            return false;
        }

        return owner.AudioSequentialController
            .CrossFadeToLoop(
                fromAsset,
                GetChannel(
                    fromActionID),
                toAsset,
                GetChannel(
                    toActionID),
                fromAsset.SequenceCrossfadeSeconds);
    }

    /// <summary>
    /// 遷移元ActionIDをENDへ移行させながら、
    /// 遷移先ActionIDのLOOPへクロスフェードします。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="fromActionID">ENDへ移行してフェードアウトするActionID。</param>
    /// <param name="toActionID">LOOPからフェードインするActionID。</param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：必要なAssetまたは再生中音声がありません。
    /// </returns>
    public static bool CrossFadeSequentialEndToLoop(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID fromActionID,
        PlayerAudioActionID toActionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                fromActionID,
                out AudioSequentialAsset fromAsset) ||
            !owner.TryGetAudioSequentialAsset(
                toActionID,
                out AudioSequentialAsset toAsset))
        {
            return false;
        }

        return owner.AudioSequentialController
            .CrossFadeEndToLoop(
                fromAsset,
                GetChannel(
                    fromActionID),
                toAsset,
                GetChannel(
                    toActionID),
                fromAsset.SequenceCrossfadeSeconds);
    }

    /// <summary>
    /// 遷移元ActionIDを通常のENDまで再生し、
    /// END完了後に遷移先ActionIDのLOOPから再生します。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="fromActionID">ENDまで再生するActionID。</param>
    /// <param name="toActionID">LOOPから再開するActionID。</param>
    /// <returns>
    /// true：遷移を開始しました。
    /// false：必要なAssetまたは再生中音声がありません。
    /// </returns>
    public static bool EndSequentialThenPlayLoop(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID fromActionID,
        PlayerAudioActionID toActionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                fromActionID,
                out AudioSequentialAsset fromAsset) ||
            !owner.TryGetAudioSequentialAsset(
                toActionID,
                out AudioSequentialAsset toAsset))
        {
            return false;
        }

        return owner.AudioSequentialController
            .EndThenPlayLoop(
                fromAsset,
                GetChannel(fromActionID),
                toAsset,
                GetChannel(toActionID));
    }

    /// <summary>
    /// END完了後に別LOOPへ移る予約を解除します。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="fromActionID">予約中の遷移元ActionID。</param>
    /// <param name="stopSourceImmediately">
    /// true：遷移元も即時停止します。
    /// false：ENDは継続し、遷移先LOOPの開始だけ取り消します。
    /// </param>
    /// <returns>
    /// true：予約を解除しました。
    /// false：対象の予約がありません。
    /// </returns>
    public static bool CancelEndSequentialTransition(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID fromActionID,
        bool stopSourceImmediately = false)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                fromActionID,
                out AudioSequentialAsset fromAsset))
        {
            return false;
        }

        return owner.AudioSequentialController
            .CancelEndThenPlayLoop(
                fromAsset,
                GetChannel(fromActionID),
                stopSourceImmediately);
    }

    /// <summary>
    /// ActionIDに対応するシーケンス音声を停止します。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="actionID">停止する行動ID。</param>
    /// <param name="immediate">
    /// true：終了音を鳴らさず即時停止します。
    /// false：AudioSequentialAssetの終了音へ遷移します。
    /// </param>
    /// <returns>
    /// true：停止対象がありました。
    /// false：停止対象がありません。
    /// </returns>
    public static bool StopSequential(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID actionID,
        bool immediate = false)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioSequentialAsset(
                actionID,
                out AudioSequentialAsset audioAsset))
        {
            return false;
        }

        int channel =
            GetChannel(
                actionID);

        return immediate
            ? owner.AudioSequentialController.StopImmediate(
                audioAsset,
                channel)
            : owner.AudioSequentialController.Stop(
                audioAsset,
                channel);
    }

    /// <summary>
    /// ActionIDに対応するOneShot音声を1回再生します。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    /// <param name="actionID">再生する行動ID。</param>
    /// <returns>
    /// true：再生要求を行いました。
    /// false：必要なAssetまたはControllerがありません。
    /// </returns>
    public static bool PlayOneShot(
        PlayerStateMachineComponent owner,
        PlayerAudioActionID actionID)
    {
        if (owner == null ||
            owner.AudioSequentialController == null ||
            !owner.TryGetAudioOneShotAsset(
                actionID,
                out AudioOneShotAsset audioAsset))
        {
            return false;
        }

        return owner.AudioSequentialController.PlayOneShot(
                   audioAsset) != null;
    }

    /// <summary>
    /// 攻撃種別に対応するActionIDを取得します。
    /// </summary>
    /// <param name="isBoostAttack">
    /// Vブースト残量を使用する攻撃か。
    /// </param>
    /// <returns>攻撃用ActionID。</returns>
    public static PlayerAudioActionID GetAttackActionID(
        bool isBoostAttack)
    {
        return isBoostAttack
            ? PlayerAudioActionID.ATTACKING_BOOST
            : PlayerAudioActionID.ATTACKING_NORMAL;
    }

    /// <summary>
    /// 攻撃種別に対応するActionIDを取得します。
    /// </summary>
    /// <param name="isBoostAttack">
    /// Vブースト残量を使用する攻撃か。
    /// </param>
    /// <returns>攻撃用ActionID。</returns>
    public static PlayerAudioActionID GetChargeActionID(
        bool isBoostAttack)
    {
        return isBoostAttack
            ? PlayerAudioActionID.BOOST_CHARGING_STAY
            : PlayerAudioActionID.BOOST_CHARGING_MOVE;
    }

    /// <summary>
    /// 被弾などでPlayerの継続行動を強制中断する際に、
    /// 現在使用する可能性があるシーケンス音声を即時停止します。
    /// </summary>
    /// <param name="owner">Player StateMachine。</param>
    public static void StopAllGameplaySequentialImmediate(
        PlayerStateMachineComponent owner)
    {
        StopSequential(
            owner,
            PlayerAudioActionID.WALKING,
            true);

        StopSequential(
            owner,
            PlayerAudioActionID.ATTACKING_NORMAL,
            true);

        StopSequential(
            owner,
            PlayerAudioActionID.ATTACKING_BOOST,
            true);

        StopSequential(
            owner,
            PlayerAudioActionID.BOOST_CHARGING_STAY,
            true);
        StopSequential(
        owner,
        PlayerAudioActionID.BOOST_CHARGING_MOVE,
        true);

        StopSequential(
            owner,
            PlayerAudioActionID.V_RUNNING,
            true);

        StopSequential(
            owner,
            PlayerAudioActionID.RAIL_GRINDING,
            true);

        StopSequential(
            owner,
            PlayerAudioActionID.RAIL_JUMPING,
            true);
    }
}

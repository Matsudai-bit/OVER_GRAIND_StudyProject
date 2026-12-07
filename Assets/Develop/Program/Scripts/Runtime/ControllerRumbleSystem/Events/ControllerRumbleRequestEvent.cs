using System;
using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>振動再生要求を疎結合に通知します。</summary>
    [CreateAssetMenu(fileName = "ControllerRumbleRequestEvent", menuName = "Controller Rumble/Request Event")]
    public sealed class ControllerRumbleRequestEvent : ScriptableObject
    {
        /// <summary>振動再生要求の通知です。</summary>
        public event Action<ControllerRumbleRequest> OnRequested;

        /// <summary>再生要求を通知します。ハンドルが必要な場合はManagerを直接使用してください。</summary>
        public void Raise(ControllerRumbleRequest request)
        {
            if (request.Preset != null) OnRequested?.Invoke(request);
        }

        /// <summary>UnityEvent等から2D振動を要求します。</summary>
        public void Raise2D(ControllerRumblePreset preset) => Raise(ControllerRumbleRequest.Create2D(preset));
    }
}

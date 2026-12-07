using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerRumbleSystem
{
    /// <summary>ゲームパッドへの物理出力を一元化します。</summary>
    public sealed class ControllerRumbleOutput
    {
        private Gamepad m_outputDevice;
        private Vector2 m_lastMotors;
        private bool m_hasOutput;

        /// <summary>指定デバイスに振動出力を適用します。</summary>
        public void Apply(Gamepad device, Vector2 motors)
        {
            if (device != null && (!device.added || !device.enabled)) device = null;
            // 旧デバイスを停止してから出力対象を切り替えます。
            if (m_outputDevice != device)
            {
                Reset();
                m_outputDevice = device;
            }
            if (device == null) return;
            if (motors.x <= 0f && motors.y <= 0f)
            {
                Reset();
                return;
            }
            if (m_hasOutput && m_lastMotors.Equals(motors)) return;
            device.SetMotorSpeeds(motors.x, motors.y);
            m_lastMotors = motors;
            m_hasOutput = true;
        }

        /// <summary>最後に出力したデバイスを停止します。</summary>
        public void Reset()
        {
            // Gamepad.currentではなく、実際に出力したデバイスを停止します。
            if (m_hasOutput && m_outputDevice != null && m_outputDevice.added)
                m_outputDevice.ResetHaptics();
            m_outputDevice = null;
            m_lastMotors = Vector2.zero;
            m_hasOutput = false;
        }

        /// <summary>デバイスの切断・リセット時に出力を停止します。</summary>
        public void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device != m_outputDevice) return;
            if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Disabled || change == InputDeviceChange.SoftReset ||
                change == InputDeviceChange.HardReset)
                Reset();
        }
    }
}

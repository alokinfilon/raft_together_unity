namespace Game.Core.Ports
{
    /// <summary>What on-screen controls may tell the game. The controls know nothing of how presses
    /// become intent, or of the device that supplies the rest of the input. Each call says where
    /// the press came from, since two controls may share an action and letting go of one must not
    /// release the other.</summary>
    public interface IControlSink
    {
        /// <summary>Negative is left, positive right, zero lets go.</summary>
        void Steer(string origin, float value);
        void Thrust(string origin, bool down);
        void PressAction();
    }
}

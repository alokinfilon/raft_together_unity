namespace Game.Core.Intent
{
    /// <summary>Turns the changing action serial into one-shot presses. The first serial it sees is a
    /// baseline, not a press, so a consumer that starts late cannot fire an old action.</summary>
    public struct ActionTrigger
    {
        int _last;

        /// <summary>Takes this serial as already seen.</summary>
        public void Rebase(int serial) => _last = serial;

        /// <summary>True once for each change of the serial, however far it jumped or wrapped.</summary>
        public bool Poll(int serial)
        {
            if (serial == _last) return false;
            _last = serial;
            return true;
        }
    }
}

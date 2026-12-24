namespace HometownStoreAccess.Core
{
    /// <summary>
    /// The message the speech output could not say (the screen reader has just closed, say), kept to be said once
    /// the output works again. The same output is tried once more only; when that fails too (a screen reader that is
    /// still closing), the next output gets it. Nothing is repeated when something newer has been said.
    /// </summary>
    public sealed class LostSpeech
    {
        private string _text;
        private bool _tryingAgain;
        private bool _failedTwice;

        /// <summary>The output failed on this text. One that follows without interrupting goes after the one kept.</summary>
        public void Failed(string text, bool interrupt)
        {
            if (_tryingAgain)
            {
                _tryingAgain = false;
                _failedTwice = true;
                _text = text;
                return;
            }
            _text = _text == null || interrupt || _failedTwice ? text : TextCleaner.Join(". ", _text, text);
            _failedTwice = false;
        }

        /// <summary>The output said something: what was lost before is old now.</summary>
        public void Said()
        {
            _tryingAgain = false;
            _failedTwice = false;
            _text = null;
        }

        /// <summary>The output was started again: the text to say now, or null. Nothing when newer text waits.</summary>
        /// <param name="otherOutput">It is another output than the one that failed.</param>
        public string Take(bool newerWaits, bool otherOutput = false)
        {
            if (_failedTwice && !otherOutput && !newerWaits) return null;
            _failedTwice = false;
            string text = newerWaits ? null : _text;
            _text = null;
            _tryingAgain = text != null;
            return text;
        }
    }
}

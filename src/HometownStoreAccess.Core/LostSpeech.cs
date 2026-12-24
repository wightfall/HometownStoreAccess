namespace HometownStoreAccess.Core
{
    /// <summary>
    /// The message the speech output could not say (the screen reader has just closed, say), kept to be said once
    /// the output works again. It is tried again once only, and not at all when something newer has been said.
    /// </summary>
    public sealed class LostSpeech
    {
        private string _text;
        private bool _tryingAgain;

        /// <summary>The output failed on this text. One that follows without interrupting goes after the one kept.</summary>
        public void Failed(string text, bool interrupt)
        {
            if (_tryingAgain)
            {
                _tryingAgain = false;
                return;
            }
            _text = _text == null || interrupt ? text : TextCleaner.Join(". ", _text, text);
        }

        /// <summary>The output said something: what was lost before is old now.</summary>
        public void Said()
        {
            _tryingAgain = false;
            _text = null;
        }

        /// <summary>The output was started again: the text to say now, or null. Nothing when newer text waits.</summary>
        public string Take(bool newerWaits)
        {
            string text = newerWaits ? null : _text;
            _text = null;
            _tryingAgain = text != null;
            return text;
        }
    }
}

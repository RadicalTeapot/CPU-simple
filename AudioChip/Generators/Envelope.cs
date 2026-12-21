namespace AudioChip.Generators
{
    internal class Envelope(int sampleRate)
    {
        public void Reset() 
        {
            _phase = 0;
            _level = 0f;
            _gate = false;
        }

        public float NextSample(float attack, float release, float min, float max, bool gate)
        {
            var attackSamples = (uint)Math.Max(0, Math.Floor(attack * sampleRate));
            var releaseSamples = (uint)Math.Max(0, Math.Floor(release * sampleRate));

            var sample = GetValue(attackSamples, releaseSamples, gate);
            return sample * (max - min) + min; // Scale to desired range
        }

        private float GetValue(uint attack, uint release, bool gate)
        {
            if (gate != _gate) // Raising or falling edge
            {
                _phase = 0; // Reset phase
                if (gate) _level = 0f; // Attack restarts from zero, release starts from the current level
            }
            _gate = gate;

            // Spread the remaining distance over the remaining samples, so that a duration change
            // mid-phase adjusts the slope without making the level jump
            if (gate)
            {
                _level = _phase < attack
                    ? _level + (1f - _level) / (attack - _phase++) // Attack phase
                    : 1f; // Sustain phase
            }
            else
            {
                _level = _phase < release
                    ? _level - _level / (release - _phase++) // Release phase
                    : 0f;
            }
            return _level;
        }

        private uint _phase;  // Samples elapsed in the current attack or release phase
        private float _level; // Current level of the envelope, between 0 and 1
        private bool _gate; // Current gate state
    }
}

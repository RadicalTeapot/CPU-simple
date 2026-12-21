using AudioChip.Configuration;
using AudioChip.Generators;
using AudioChip.Processors;
using AudioChip.Storage;

namespace AudioChip
{
    internal class AudioChain(AudioConfiguration configuration, Voice voice)
    {
        public float GetSample()
        {
            var level = _envelope.NextSample(voice.Envelope.Attack, voice.Envelope.Release, 0.0f, 1.0f, voice.Gate);

            var fltCutoff = (int)((voice.Filter.UseEnvelope ? level : 1) * voice.Filter.Cutoff);
            _filter.SetFilterSlope(voice.Filter.Slope); // Safe to call every sample, as it will only update if the value has changed
            _filter.SetCutoff(fltCutoff, voice.Filter.Type); // Safe to call every sample, as it will only update if the value has changed

            var osc = _pulseWaveOscillator.NextSample(voice.Frequency, voice.PulseWidth);
            var filtered = _filter.Apply(osc);
            var output = _vca.Apply(filtered, level * voice.Envelope.Sustain);
            return Math.Clamp(output, -1.0f, 1.0f);
        }

        private readonly PulseWaveOscillator _pulseWaveOscillator = new(configuration.SampleRate, 0.0f);
        private readonly Processors.Filter _filter = new(configuration.SampleRate);
        private readonly Attenuator _vca = new();
        private readonly Generators.Envelope _envelope = new(configuration.SampleRate);
    }
}

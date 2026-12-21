using AudioChip.Configuration;
using AudioChip.Storage;

namespace AudioChip.Tests
{
    [TestFixture]
    internal class AudioChain_tests
    {
        private const int SampleRate = 100;
        private static AudioConfiguration Config => new(SampleRate: SampleRate, BufferSize: 10, CpuClockRate: 100);

        private const int FilterSampleRate = 8000;
        private static AudioConfiguration FilterConfig => new(SampleRate: FilterSampleRate, BufferSize: 10, CpuClockRate: 100);

        [Test]
        public void GetSample_WithGateOff_ReturnsZero()
        {
            var voice = Voice.Default;
            voice.Gate = false;
            var chain = new AudioChain(Config, voice);

            Assert.That(chain.GetSample(), Is.EqualTo(0.0f));
        }

        [Test]
        public void GetSample_WithGateOn_ReturnsNonZero()
        {
            var voice = Voice.Default;
            voice.Gate = true;
            var chain = new AudioChain(Config, voice);

            // Voice.Default uses a default envelope with attack=0 so the oscillator envelope opens immediately
            Assert.That(chain.GetSample(), Is.Not.EqualTo(0.0f));
        }

        [Test]
        public void GetSample_FilterUseEnvelopeTrue_FilterStaysOpenAtStartOfRelease()
        {
            var voice = Voice.Default;
            voice.Envelope = new Envelope(attack: 0f, sustain: 1.0f, release: 1.0f);
            voice.Filter = new Filter(1000, FilterType.LowPass, FilterSlope.Slope12dB, useEnvelope: true);
            var chain = new AudioChain(FilterConfig, voice);

            voice.Gate = true;
            chain.GetSample(); // envelope with attack=0 so the oscillator envelope opens immediately
            voice.Gate = false;
            var sample = chain.GetSample();

            Assert.That(Math.Abs(sample), Is.GreaterThan(0.01f));
        }

        [Test]
        public void GetSample_AlwaysReturnsValueInRange()
        {
            var voice = Voice.Default;
            voice.Gate = true;
            var chain = new AudioChain(Config, voice);

            for (int i = 0; i < SampleRate * 2; i++)
            {
                var sample = chain.GetSample();
                Assert.That(sample, Is.InRange(-1.0f, 1.0f), $"Sample {i} out of range: {sample}");
            }
        }
    }
}

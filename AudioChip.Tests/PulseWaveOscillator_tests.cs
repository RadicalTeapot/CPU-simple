using AudioChip.Generators;

namespace AudioChip.Tests
{
    [TestFixture]
    internal class PulseWaveOscillator_tests
    {
        private const int SampleRate = 16;
        private const float Tolerance = 1e-4f;
        [Test]
        public void NextSample_PhaseIsZero_ReturnsPositiveOne()
        {
            var osc = new PulseWaveOscillator(SampleRate, phase: 0.0f);

            Assert.That(osc.NextSample(frequency: 1, dutyCycle: 0.5f), Is.EqualTo(1.0f));
        }

        [Test]
        public void NextSample_PhaseExceedsDutyCycle_ReturnsNegativeOne()
        {
            var osc = new PulseWaveOscillator(SampleRate, phase: 0.75f);

            Assert.That(osc.NextSample(frequency: 1, dutyCycle: 0.5f), Is.EqualTo(-1.0f));
        }

        [TestCase(0.0625f, 1, 15)] // 1/16 duty cycle, 1 high sample, 15 low samples in one period
        [TestCase(0.125f,  2, 14)] // 1/8 duty cycle, 2 high samples, 14 low samples in one period
        [TestCase(0.25f,   4, 12)] // 1/4 duty cycle, 4 high samples, 12 low samples in one period
        [TestCase(0.5f,    8,  8)] // 1/2 duty cycle, 8 high samples, 8 low samples in one period
        public void NextSample_DutyCycleRatioOverOnePeriod_CorrectHighLowCount(float dutyCycle, int expectedHigh, int expectedLow)
        {
            var frequency = 1; // Period of 16 samples at sample rate
            var osc = new PulseWaveOscillator(SampleRate, phase: 0.0f);

            int high = 0, low = 0;
            for (int i = 0; i < SampleRate; i++)
            {
                var s = osc.NextSample(frequency, dutyCycle: dutyCycle);
                if (s > 0) high++; else low++;
            }

            Assert.Multiple(() =>
            {
                Assert.That(high, Is.EqualTo(expectedHigh));
                Assert.That(low, Is.EqualTo(expectedLow));
            });
        }

        [Test]
        public void NextSample_PhaseWrapsAfterOnePeriod_FirstSampleOfNextPeriodIsPositiveOne()
        {
            var frequency = 1; var dutyCycle = 0.5f;
            var osc = new PulseWaveOscillator(SampleRate, phase: 0.0f);

            for (int i = 0; i < SampleRate; i++)
                osc.NextSample(frequency, dutyCycle);

            // Phase should have wrapped back to ~0; first sample of next period should be +1
            Assert.That(osc.NextSample(frequency, dutyCycle), Is.EqualTo(1.0f).Within(Tolerance));
        }

        [Test]
        public void SetPhase_ReturnsNewPhase()
        {
            var osc = new PulseWaveOscillator(SampleRate, phase: 0.0f);

            Assert.That(osc.SetPhase(0.3f), Is.EqualTo(0.3f).Within(Tolerance));
        }

        [Test]
        public void SetPhase_WithValueGreaterThanOne_WrapsAroundModuloOne()
        {
            var osc = new PulseWaveOscillator(SampleRate, phase: 0.0f);

            Assert.That(osc.SetPhase(1.75f), Is.EqualTo(0.75f).Within(Tolerance));
        }

        [Test]
        public void SetPhase_AffectsNextSampleOutput()
        {
            var dutyCycle = 0.5f;
            var osc = new PulseWaveOscillator(SampleRate, phase: 0.0f);
            osc.SetPhase(0.75f); // above 0.5 duty cycle

            Assert.That(osc.NextSample(1, dutyCycle), Is.EqualTo(-1.0f));
        }
    }
}

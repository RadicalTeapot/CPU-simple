using AudioChip.Storage;
using ProcessorFilter = AudioChip.Processors.Filter;

namespace AudioChip.Tests
{
    [TestFixture]
    internal class Filter_tests
    {
        private const int SampleRate = 100;
        private const int Cutoff = 10;
        private const int QuarterSampleRate = SampleRate / 4;
        private const int SettleTime = 50; // Number of samples to allow the filter to settle
        private const float Tolerance = 1e-3f; // Tolerance for floating-point comparisons

        /// <summary>
        /// Low-pass biquads have a gain of 1 for DC signals, so a DC signal should pass unchanged.
        /// </summary>
        [TestCase(FilterSlope.Slope12dB)]
        [TestCase(FilterSlope.Slope24dB)]
        public void Apply_LowPassFilter_DcSignalPassesUnchanged(FilterSlope slope)
        {
            var filter = CreateFilter(Cutoff, FilterType.LowPass, slope);

            var dcInput = 1.0f;
            var output = 0.0f;
            for (int i = 0; i < SettleTime; i++)
                output = filter.Apply(dcInput);

            Assert.That(output, Is.EqualTo(dcInput).Within(Tolerance));
        }

        /// <summary>
        /// High-pass biquads have a gain of 0 for DC signals, so a DC signal should converge to zero.
        /// </summary>
        [TestCase(FilterSlope.Slope12dB)]
        [TestCase(FilterSlope.Slope24dB)]
        public void Apply_HighPassFilter_DcSignalConvergesToZero(FilterSlope slope)
        {
            // DC gain of a HPF biquad is 0; DC input should be blocked entirely.
            var filter = CreateFilter(Cutoff, FilterType.HighPass, slope);

            var dcInput = 1.0f;
            var output = 1.0f;
            for (int i = 0; i < SettleTime; i++)
                output = filter.Apply(dcInput);

            Assert.That(output, Is.EqualTo(0.0f).Within(Tolerance));
        }

        /// <summary>
        /// Low-pass biquads have a gain of zero at Nyquist (b0 − b1 + b2 = 0), a Nyquist signal should converge to zero.
        /// </summary>
        [TestCase(FilterSlope.Slope12dB)]
        [TestCase(FilterSlope.Slope24dB)]
        public void Apply_LowPassFilter_NyquistSignalConvergesToZero(FilterSlope slope)
        {
            var filter = CreateFilter(Cutoff, FilterType.LowPass, slope);

            var output = 1.0f;
            for (int i = 0; i < SettleTime; i++)
                output = filter.Apply(NyquistSample(i));

            Assert.That(output, Is.EqualTo(0.0f).Within(Tolerance));
        }

        /// <summary>
        /// High-pass biquads have a gain of exactly 1 at Nyquist (both numerator and denominator reduce to 2(1 + cos w0)), a Nyquist signal should pass unchanged.
        /// </summary>
        [TestCase(FilterSlope.Slope12dB)]
        [TestCase(FilterSlope.Slope24dB)]
        public void Apply_HighPassFilter_NyquistSignalPassesUnchanged(FilterSlope slope)
        {
            var filter = CreateFilter(Cutoff, FilterType.HighPass, slope);

            var input = 0.0f;
            var output = 0.0f;
            for (int i = 0; i < SettleTime; i++)
            {
                input = NyquistSample(i);
                output = filter.Apply(input);
            }

            Assert.That(output, Is.EqualTo(input).Within(Tolerance));
        }

        /// <summary>
        /// At the cutoff a Butterworth biquad has a gain of Q (≈0.707, -3 dB), four-pole squares it (0.5, -6 dB).
        /// </summary>
        [TestCase(FilterType.LowPass, FilterSlope.Slope12dB, 0.7071f)]
        [TestCase(FilterType.LowPass, FilterSlope.Slope24dB, 0.5f)]
        [TestCase(FilterType.HighPass, FilterSlope.Slope12dB, 0.7071f)]
        [TestCase(FilterType.HighPass, FilterSlope.Slope24dB, 0.5f)]
        public void Apply_SignalAtCutoff_AttenuatedByExpectedGain(FilterType type, FilterSlope slope, float expectedGain)
        {
            var filter = CreateFilter(QuarterSampleRate, type, slope);

            Assert.That(MeasureGainAtQuarterSampleRate(filter), Is.EqualTo(expectedGain).Within(Tolerance));
        }

        [TestCase(FilterSlope.Slope12dB, FilterSlope.Slope24dB, 0.5f)]
        [TestCase(FilterSlope.Slope24dB, FilterSlope.Slope12dB, 0.7071f)]
        public void SetFilterSlope_AfterCutoff_UsesNewSlopeWithExistingCutoff(FilterSlope initialSlope, FilterSlope newSlope, float expectedGain)
        {
            var filter = CreateFilter(QuarterSampleRate, FilterType.LowPass, initialSlope);

            filter.SetFilterSlope(newSlope);

            Assert.That(MeasureGainAtQuarterSampleRate(filter), Is.EqualTo(expectedGain).Within(Tolerance));
        }

        [TestCase(FilterSlope.Slope12dB, 0.7071f)]
        [TestCase(FilterSlope.Slope24dB, 0.5f)]
        public void SetCutoff_AfterInitialCutoff_RecalculatesCoefficients(FilterSlope slope, float expectedGain)
        {
            var filter = CreateFilter(Cutoff, FilterType.LowPass, slope);

            filter.SetCutoff(QuarterSampleRate, FilterType.LowPass);

            Assert.That(MeasureGainAtQuarterSampleRate(filter), Is.EqualTo(expectedGain).Within(Tolerance));
        }

        /// <summary>
        /// Changing only the type (same cutoff) must still recalculate the coefficients: a low-pass that becomes
        /// a high-pass should let a Nyquist signal through unchanged.
        /// </summary>
        [TestCase(FilterSlope.Slope12dB)]
        [TestCase(FilterSlope.Slope24dB)]
        public void SetCutoff_SameCutoffDifferentType_RecalculatesCoefficients(FilterSlope slope)
        {
            var filter = CreateFilter(Cutoff, FilterType.LowPass, slope);

            filter.SetCutoff(Cutoff, FilterType.HighPass);

            var input = 0.0f;
            var output = 0.0f;
            for (int i = 0; i < SettleTime; i++)
            {
                input = NyquistSample(i);
                output = filter.Apply(input);
            }
            Assert.That(output, Is.EqualTo(input).Within(Tolerance));
        }


        [Test]
        public void Reset_ClearsFilterState_OutputMatchesFreshFilter()
        {
            var filter = CreateFilter(Cutoff, FilterType.LowPass, FilterSlope.Slope12dB);

            // Record output for the very first sample (zero internal state)
            var firstOutput = filter.Apply(1.0f);

            // Let the filter build up internal state
            for (int i = 0; i < 100; i++)
                filter.Apply(0.5f);

            filter.Reset();

            // After reset the internal state is zero again; same input should give same output
            Assert.That(filter.Apply(1.0f), Is.EqualTo(firstOutput).Within(1e-6f));
        }

        /// <summary>
        /// Creates a filter with the given cutoff, type, and slope, using the fixed sample rate.
        /// </summary>
        private static ProcessorFilter CreateFilter(int cutoff, FilterType type, FilterSlope slope)
        {
            var filter = new ProcessorFilter(SampleRate);
            filter.SetFilterSlope(slope);
            filter.SetCutoff(cutoff, type);
            return filter;
        }

        /// <summary>
        /// Settles the filter on a unit sine at a quarter of the sample rate and returns its output amplitude.
        /// Consecutive samples are 90° apart at that frequency (half the Nyquist frequency), so sqrt(y[n]² + y[n+1]²) is the exact amplitude.
        /// </summary>
        private static float MeasureGainAtQuarterSampleRate(ProcessorFilter filter)
        {
            for (int i = 0; i < SettleTime; i++)
                filter.Apply(SineSample(QuarterSampleRate, i));
            var y0 = filter.Apply(SineSample(QuarterSampleRate, SettleTime));
            var y1 = filter.Apply(SineSample(QuarterSampleRate, SettleTime + 1));
            return MathF.Sqrt(y0 * y0 + y1 * y1);
        }

        /// <summary>
        /// Sample of a unit-amplitude signal at the Nyquist frequency: +1, -1, +1, -1...
        /// </summary>
        private static float NyquistSample(int index) => index % 2 == 0 ? 1.0f : -1.0f;

        /// <summary>
        /// Sample of a unit-amplitude sine wave at the given frequency.
        /// </summary>
        private static float SineSample(int frequency, int index) => MathF.Sin(2f * MathF.PI * frequency * index / SampleRate);
    }
}

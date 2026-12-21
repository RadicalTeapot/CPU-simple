using AudioChip.Generators;

namespace AudioChip.Tests
{
    [TestFixture]
    internal class Envelope_tests
    {
        private const int SampleRate = 100;
        private const float Attack = 0.1f;
        private const float Release = 0.2f;
        private const float Tolerance = 1e-4f;

        /// <summary>
        /// Values during the attack phase should increase linearly from min to max over the specified attack duration
        /// </summary>
        [Test]
        public void NextSample_AttackPhase_LinearValueProgression()
        {
            var env = new Envelope(SampleRate);
            var attackDuration = 0.5f; // 50 samples at SampleRate=100
            var attackSamples = (int)(attackDuration * SampleRate);

            float lastValue, expectedValue;
            for (int i = 0; i < attackSamples; i++)
            {
                lastValue = env.NextSample(attackDuration, Release, min: 0f, max: 1f, gate: true);
                expectedValue = (i + 1) / (float)attackSamples; // Expected value increases linearly from 0 to 1 over the attack duration
                Assert.That(lastValue, Is.EqualTo(expectedValue).Within(Tolerance));
            }
        }

        /// <summary>
        /// Level during sustain phase should be equal to max
        /// </summary>
        [Test]
        public void NextSample_SustainPhase_ReturnsMax()
        {
            var env = new Envelope(SampleRate);
            var max = 0.5f;
            var attackSamples = (int)(Attack * SampleRate);
            for (int i = 0; i < attackSamples; i++)
                env.NextSample(Attack, Release, min: 0f, max: max, gate: true);

            var sustainValue = env.NextSample(Attack, Release, min: 0f, max: max, gate: true);
            Assert.That(sustainValue, Is.EqualTo(max));
        }

        /// <summary>
        /// Values during the release phase should decrease linearly from max to min over the specified release duration
        /// </summary>
        [Test]
        public void NextSample_ReleasePhase_LinearValueProgression()
        {
            var env = new Envelope(SampleRate);
            var max = 1f;
            var releaseDuration = 0.5f; // 50 samples at SampleRate=100
            var releaseSamples = (int)(releaseDuration * SampleRate);
            env.NextSample(attack: 0, releaseDuration, min: 0f, max: max, gate: true); // Start the envelope at max

            float lastValue, expectedValue;
            for (int i = 0; i < releaseSamples; i++)
            {
                lastValue = env.NextSample(attack: 0, releaseDuration, min: 0f, max: max, gate: false);
                expectedValue = max - (i + 1) / (float)releaseSamples; // Expected value decreases linearly from 1 to 0 over the release duration
                Assert.That(lastValue, Is.EqualTo(expectedValue).Within(Tolerance));
            }
        }

        /// <summary>
        /// First sample after the release phase completes should return to min
        /// </summary>
        [Test]
        public void NextSample_EndOfReleasePhase_ReturnsMin()
        {
            var env = new Envelope(SampleRate);
            var min = 0f;
            env.NextSample(attack: 0, Release, min: min, max: 1f, gate: true);
            for (int i = 0; i < Release * SampleRate; i++)
                env.NextSample(attack: 0, Release, min: min, max: 1f, gate: false); // Complete the release phase

            var lastRelease = env.NextSample(attack: 0, Release, min: min, max: 1f, gate: false); // Next sample after release phase

            Assert.That(lastRelease, Is.EqualTo(min));
        }

        /// <summary>
        /// First sample of the attack phase with zero attack time should immediately return sustain level (max)
        /// </summary>
        [Test]
        public void NextSample_ZeroAttack_FirstGateSampleReturnsMax()
        {
            var env = new Envelope(SampleRate);
            var max = 1f;

            var first = env.NextSample(attack: 0f, release: 0f, min: 0f, max: max, gate: true);

            Assert.That(first, Is.EqualTo(max));
        }

        /// <summary>
        /// First sample of the release phase with zero release time should immediately return to min
        /// </summary>
        [Test]
        public void NextSample_ZeroRelease_FirstReleaseSampleReturnsMin()
        {
            var env = new Envelope(SampleRate);
            var min = 0f;
            for (int i = 0; i < SampleRate; i++)
                env.NextSample(attack: 0f, release: 0f, min: min, max: 1f, gate: true);

            var first = env.NextSample(attack: 0f, release: 0f, min: min, max: 1f, gate: false);

            Assert.That(first, Is.EqualTo(min));
        }

        /// <summary>
        /// If the gate is released before the attack phase completes, the envelope should not reach max and should start releasing from the current level
        /// </summary>
        [Test]
        public void NextSample_GateShorterThanAttack_EnvelopeDoesntReachMax()
        {
            var env = new Envelope(SampleRate);
            var attackDuration = 0.5f; // 50 samples at SampleRate=100
            var gateDurationSamples = (int)(0.25f * SampleRate); // Gate is held for 25 samples at SampleRate=100 (half the attack duration)

            var lastValue = 0f;
            for (int i = 0; i < gateDurationSamples; i++)
            {
                lastValue = env.NextSample(attackDuration, Release, min: 0f, max: 1f, gate: true);
            }
            Assert.That(lastValue, Is.EqualTo(0.5f).Within(Tolerance)); // 0.5 since the gate duration is half of the attack duration

            lastValue = env.NextSample(attackDuration, Release, min: 0f, max: 1f, gate: false);
            Assert.That(lastValue, Is.LessThan(0.5f));
        }

        /// <summary>
        /// A gate re-trigger during the release phase should restart the attack phase from zero, not from the level reached when the gate was released
        /// </summary>
        [Test]
        public void NextSample_GateDuringRelease_EnvelopeRestartsFromZero()
        {
            var env = new Envelope(SampleRate);
            var attackDuration = 0.1f; // 10 samples at SampleRate=100
            var releaseDuration = 0.2f; // 20 samples at SampleRate=100

            // Start the envelope and let it reach max
            for (int i = 0; i < attackDuration * SampleRate; i++)
                env.NextSample(attackDuration, releaseDuration, min: 0f, max: 1f, gate: true);
            // Release the envelope for a few samples
            for (int i = 0; i < releaseDuration * SampleRate / 2; i++)
                env.NextSample(attackDuration, releaseDuration, min: 0f, max: 1f, gate: false);

            // Re-trigger the gate
            var firstAfterRetrigger = env.NextSample(attackDuration, releaseDuration, min: 0f, max: 1f, gate: true);
            Assert.That(firstAfterRetrigger, Is.EqualTo(1f / (attackDuration * SampleRate)).Within(Tolerance));
        }

        /// <summary>
        /// When the attack duration is changed during the attack phase, the envelope should adjust its rate of increase accordingly, continuing to rise towards max from its current level
        /// </summary>
        [Test]
        public void NextSample_AttackDurationChangesDuringAttackPhase_ShorterAttackDuration_EnvelopeAdjustsRate()
        {
            var env = new Envelope(SampleRate);
            var initialAttackDuration = 0.5f; // 50 samples at SampleRate=100

            var newAttackDuration = 0.25f; // 25 samples at SampleRate=100
            var samplesBeforeChange = 10; // Change attack duration after 10 samples
            var expectedValueBeforeChange = samplesBeforeChange / (initialAttackDuration * SampleRate); // Expected value after 10 samples with initial attack duration

            var lastValue = 0f;
            for (int i = 0; i < samplesBeforeChange; i++)
                lastValue = env.NextSample(initialAttackDuration, Release, min: 0f, max: 1f, gate: true);
            Assert.That(lastValue, Is.EqualTo(expectedValueBeforeChange).Within(Tolerance));

            var remainingSamples = (int)(newAttackDuration * SampleRate) - samplesBeforeChange;
            for (int i = 0; i < remainingSamples; i++)
            {
                var sample = env.NextSample(newAttackDuration, Release, min: 0f, max: 1f, gate: true);
                var expectedValue = lastValue + (i + 1) * (1f - lastValue) / remainingSamples; // Rises linearly from the current level to 1 over the remaining samples
                Assert.That(sample, Is.EqualTo(expectedValue).Within(Tolerance));
            }
        }

        /// <summary>
        /// When the attack duration is changed during the attack phase, the envelope should adjust its rate of increase accordingly, continuing to rise towards max from its current level
        /// </summary>
        [Test]
        public void NextSample_AttackDurationChangesDuringAttackPhase_LongerAttackDuration_EnvelopeAdjustsRate()
        {
            var env = new Envelope(SampleRate);
            var initialAttackDuration = 0.5f; // 50 samples at SampleRate=100

            var newAttackDuration = 1.0f; // 100 samples at SampleRate=100
            var samplesBeforeChange = 10; // Change attack duration after 10 samples
            var expectedValueBeforeChange = samplesBeforeChange / (initialAttackDuration * SampleRate); // Expected value after 10 samples with initial attack duration

            var lastValue = 0f;
            for (int i = 0; i < samplesBeforeChange; i++)
                lastValue = env.NextSample(initialAttackDuration, Release, min: 0f, max: 1f, gate: true);
            Assert.That(lastValue, Is.EqualTo(expectedValueBeforeChange).Within(Tolerance));

            var remainingSamples = (int)(newAttackDuration * SampleRate) - samplesBeforeChange;
            for (int i = 0; i < remainingSamples; i++)
            {
                var sample = env.NextSample(newAttackDuration, Release, min: 0f, max: 1f, gate: true);
                var expectedValue = lastValue + (i + 1) * (1f - lastValue) / remainingSamples; // Rises linearly from the current level to 1 over the remaining samples
                Assert.That(sample, Is.EqualTo(expectedValue).Within(Tolerance));
            }
        }

        /// <summary>
        /// When the attack duration is changed during the attack phase to a value shorter than what has already elapsed, the envelope should immediately jump to max
        /// </summary>
        [Test]
        public void NextSample_AttackDurationChangesDuringAttackPhase_AttackDurationShorterThanElapsed_EnvelopeJumpsToMax()
        {
            var env = new Envelope(SampleRate);
            var initialAttackDuration = 0.5f; // 50 samples at SampleRate=100
            var newAttackDuration = 0.1f; // 10 samples at SampleRate=100
            var samplesBeforeChange = 20; // Change attack duration after 20 samples, longer than the new attack duration
            for (int i = 0; i < samplesBeforeChange; i++)
                env.NextSample(initialAttackDuration, Release, min: 0f, max: 1f, gate: true);
            var firstAfterChange = env.NextSample(newAttackDuration, Release, min: 0f, max: 1f, gate: true);
            Assert.That(firstAfterChange, Is.EqualTo(1f));
        }

        /// <summary>
        /// When the attack duration becomes longer during the sustain phase, the envelope should stay at max: the attack phase is already complete and shouldn't resume
        /// </summary>
        [Test]
        public void NextSample_AttackDurationChangesDuringSustainPhase_LongerAttackDuration_EnvelopeStaysAtMax()
        {
            var env = new Envelope(SampleRate);
            var initialAttackDuration = 0.1f; // 10 samples at SampleRate=100
            var newAttackDuration = 0.5f; // 50 samples at SampleRate=100

            // Start the envelope and let it reach the sustain phase
            for (int i = 0; i <= initialAttackDuration * SampleRate; i++)
                env.NextSample(initialAttackDuration, Release, min: 0f, max: 1f, gate: true);

            // Change attack duration during sustain phase, and hold the gate for longer than the new attack duration
            for (int i = 0; i <= newAttackDuration * SampleRate; i++)
            {
                var sample = env.NextSample(newAttackDuration, Release, min: 0f, max: 1f, gate: true);
                Assert.That(sample, Is.EqualTo(1f));
            }
        }

        /// <summary>
        /// When the attack duration is changed during the release phase, the envelope should continue to fall towards min at the rate determined by the current release duration.
        /// </summary>
        [Test]
        public void NextSample_AttackDurationChangesDuringReleasePhase_EnvelopeContinuesToFallAtCurrentReleaseRate()
        {
            var env = new Envelope(SampleRate);
            var initialAttackDuration = 0.1f;
            var initialReleaseDuration = 0.5f;
            var newAttackDuration = 0.2f;

            // Start the envelope and let it reach max
            for (int i = 0; i < initialAttackDuration * SampleRate; i++)
                env.NextSample(initialAttackDuration, initialReleaseDuration, min: 0f, max: 1f, gate: true);

            // Release the envelope for a few samples
            var samplesBeforeChange = 10;
            var lastValue = 0f;
            for (int i = 0; i < samplesBeforeChange; i++)
                lastValue = env.NextSample(initialAttackDuration, initialReleaseDuration, min: 0f, max: 1f, gate: false);

            // Change attack duration during release phase
            var firstAfterChange = env.NextSample(newAttackDuration, initialReleaseDuration, min: 0f, max: 1f, gate: false);
            Assert.That(firstAfterChange, Is.LessThan(lastValue)); // Envelope should continue to fall towards min
        }

        /// <summary>
        /// When the release duration is changed during the release phase, the envelope should adjust its rate of decrease accordingly, continuing to fall towards min from its current level
        /// </summary>
        [Test]
        public void NextSample_ReleaseDurationChangesDuringReleasePhase_ShorterReleaseDuration_EnvelopeAdjustsRate()
        {
            var env = new Envelope(SampleRate);
            var initialReleaseDuration = 0.5f; // 50 samples at SampleRate=100

            var newReleaseDuration = 0.25f; // 25 samples at SampleRate=100
            var samplesBeforeChange = 10; // Change release duration after 10 samples
            var expectedValueBeforeChange = 1f - samplesBeforeChange / (initialReleaseDuration * SampleRate); // Expected value after 10 samples with initial release duration

            env.NextSample(attack: 0f, initialReleaseDuration, min: 0f, max: 1f, gate: true); // Start the envelope at max

            var lastValue = 0f;
            for (int i = 0; i < samplesBeforeChange; i++)
                lastValue = env.NextSample(attack: 0f, initialReleaseDuration, min: 0f, max: 1f, gate: false);
            Assert.That(lastValue, Is.EqualTo(expectedValueBeforeChange).Within(Tolerance));

            var remainingSamples = (int)(newReleaseDuration * SampleRate) - samplesBeforeChange;
            for (int i = 0; i < remainingSamples; i++)
            {
                var sample = env.NextSample(attack: 0f, newReleaseDuration, min: 0f, max: 1f, gate: false);
                var expectedValue = lastValue - (i + 1) * lastValue / remainingSamples; // Falls linearly from the current level to 0 over the remaining samples
                Assert.That(sample, Is.EqualTo(expectedValue).Within(Tolerance));
            }
        }

        /// <summary>
        /// When the release duration is changed during the release phase, the envelope should adjust its rate of decrease accordingly, continuing to fall towards min from its current level
        /// </summary>
        [Test]
        public void NextSample_ReleaseDurationChangesDuringReleasePhase_LongerReleaseDuration_EnvelopeAdjustsRate()
        {
            var env = new Envelope(SampleRate);
            var initialReleaseDuration = 0.5f; // 50 samples at SampleRate=100

            var newReleaseDuration = 1.0f; // 100 samples at SampleRate=100
            var samplesBeforeChange = 10; // Change release duration after 10 samples
            var expectedValueBeforeChange = 1f - samplesBeforeChange / (initialReleaseDuration * SampleRate); // Expected value after 10 samples with initial release duration

            env.NextSample(attack: 0f, initialReleaseDuration, min: 0f, max: 1f, gate: true); // Start the envelope at max

            var lastValue = 0f;
            for (int i = 0; i < samplesBeforeChange; i++)
                lastValue = env.NextSample(attack: 0f, initialReleaseDuration, min: 0f, max: 1f, gate: false);
            Assert.That(lastValue, Is.EqualTo(expectedValueBeforeChange).Within(Tolerance));

            var remainingSamples = (int)(newReleaseDuration * SampleRate) - samplesBeforeChange;
            for (int i = 0; i < remainingSamples; i++)
            {
                var sample = env.NextSample(attack: 0f, newReleaseDuration, min: 0f, max: 1f, gate: false);
                var expectedValue = lastValue - (i + 1) * lastValue / remainingSamples; // Falls linearly from the current level to 0 over the remaining samples
                Assert.That(sample, Is.EqualTo(expectedValue).Within(Tolerance));
            }
        }

        /// <summary>
        /// When the release duration is changed during the release phase to a value shorter than what has already elapsed, the envelope should immediately jump to min
        /// </summary>
        [Test]
        public void NextSample_ReleaseDurationChangesDuringReleasePhase_ReleaseDurationShorterThanElapsed_EnvelopeJumpsToMin()
        {
            var env = new Envelope(SampleRate);
            var initialReleaseDuration = 0.5f; // 50 samples at SampleRate=100
            var newReleaseDuration = 0.1f; // 10 samples at SampleRate=100
            var samplesBeforeChange = 20; // Change release duration after 20 samples, longer than the new release duration
            env.NextSample(attack: 0f, initialReleaseDuration, min: 0f, max: 1f, gate: true); // Start the envelope at max
            for (int i = 0; i < samplesBeforeChange; i++)
                env.NextSample(attack: 0f, initialReleaseDuration, min: 0f, max: 1f, gate: false);
            var firstAfterChange = env.NextSample(attack: 0f, newReleaseDuration, min: 0f, max: 1f, gate: false);
            Assert.That(firstAfterChange, Is.EqualTo(0f));
        }

        /// <summary>
        /// When the release duration is changed during the attack phase, the envelope should continue to rise towards max at the rate determined by the current attack duration.
        /// </summary>
        [Test]
        public void NextSample_ReleaseDurationChangesDuringAttackPhase_EnvelopeContinuesToRiseAtCurrentAttackRate()
        {
            var env = new Envelope(SampleRate);
            var attackDuration = 0.5f; // 50 samples at SampleRate=100
            var initialReleaseDuration = 0.1f;
            var newReleaseDuration = 0.2f;

            // Let the envelope rise for a few samples
            var samplesBeforeChange = 10;
            for (int i = 0; i < samplesBeforeChange; i++)
                env.NextSample(attackDuration, initialReleaseDuration, min: 0f, max: 1f, gate: true);

            // Change release duration during attack phase
            var firstAfterChange = env.NextSample(attackDuration, newReleaseDuration, min: 0f, max: 1f, gate: true);
            Assert.That(firstAfterChange, Is.EqualTo((samplesBeforeChange + 1) / (attackDuration * SampleRate)).Within(Tolerance));
        }

        /// <summary>
        /// Resetting the envelope should restart the attack phase from zero, regardless of the current level or phase
        /// </summary>
        [Test]
        public void Reset_RestartsAttackFromBeginning()
        {
            var env = new Envelope(SampleRate);
            for (int i = 0; i < Attack * SampleRate * 0.5f; i++)
                env.NextSample(Attack, Release, min: 0f, max: 1f, gate: true);

            env.Reset();

            var firstAfterReset = env.NextSample(Attack, Release, min: 0f, max: 1f, gate: true);
            Assert.That(firstAfterReset, Is.EqualTo(1f / (Attack * SampleRate)).Within(Tolerance));
        }
    }
}

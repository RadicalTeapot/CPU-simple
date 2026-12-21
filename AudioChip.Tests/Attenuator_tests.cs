using AudioChip.Processors;

namespace AudioChip.Tests
{
    [TestFixture]
    internal class Attenuator_tests
    {
        [TestCase(1.0f,  1.0f,  1.00f)] // Test no scaling
        [TestCase(1.0f,  0.5f,  0.50f)] // Test scaling down
        [TestCase(1.0f, 2.0f,   2.00f)] // Test scaling up
        [TestCase(0.5f,  0.5f,  0.25f)] // Test less than one input
        [TestCase(1.0f,  0.0f,  0.00f)] // Test zero level
        [TestCase(-1.0f, 0.5f, -0.50f)] // Test negative input
        public void Apply_ReturnsInputScaledByLevel(float input, float level, float expected)
        {
            var attenuator = new Attenuator();

            Assert.That(attenuator.Apply(input, level), Is.EqualTo(expected).Within(1e-6f));
        }
    }
}

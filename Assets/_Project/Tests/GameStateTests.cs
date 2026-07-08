using NetcodeDemo.Core;
using NUnit.Framework;

namespace NetcodeDemo.Tests
{
    /// <summary>
    /// Placeholder edit-mode test that proves the test assembly compiles and runs.
    /// Netcode integration tests (using NGO's NetcodeIntegrationTest) will be added
    /// alongside the gameplay logic.
    /// </summary>
    public class GameStateTests
    {
        [Test]
        public void DefaultState_IsBooting()
        {
            const GameState initial = default;
            Assert.AreEqual(GameState.Booting, initial);
        }
    }
}

using NUnit.Framework;
using UnityEngine;

namespace Game.Core.Tests
{
    /// <summary>저장된 적 없는 대본 변수는 선언 초깃값을 돌려준다 - 실패하면 Yarn의 visited()가 계속 거짓이다.</summary>
    public class YarnEncounterVariableStorageTests
    {
        private GameObject host;

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(host);

        [Test]
        public void UnsetVariable_ReturnsDeclaredInitialValue()
        {
            host = new GameObject("YarnStorage");
            var storage = host.AddComponent<YarnEncounterVariableStorage>();
            var program = new Yarn.Program();
            program.InitialValues.Add("$visits", new Yarn.Operand(3f));
            storage.Program = program;

            Assert.IsTrue(storage.TryGetValue<float>("$visits", out var value));
            Assert.AreEqual(3f, value);
            Assert.IsFalse(storage.TryGetValue<float>("$unknown", out _));
        }
    }
}

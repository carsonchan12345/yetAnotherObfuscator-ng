using System;
using System.Linq;
using dnlib.DotNet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using yetAnotherObfuscator;

namespace YetAnotherObfuscator.Tests
{
    [TestClass]
    public class VirtualizationObfuscatorTests
    {
        [TestMethod]
        public void VirtualizationInjectsInterpreterWithoutHostReference()
        {
            string assemblyPath = TestAssemblyFactory.CompileSampleAssembly();
            using ModuleDefMD module = ModuleDefMD.Load(assemblyPath);

            VirtualizationObfuscator.Apply(module);

            bool hasHostAssemblyRef = module.GetAssemblyRefs().Any(r => string.Equals(r.Name, "yetAnotherObfuscator", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(hasHostAssemblyRef, "Virtualized module should not reference the obfuscator host assembly.");

            var helperTypes = module.Types.Where(t => t.Namespace == "yetAnotherObfuscator").Select(t => t.Name).ToList();
            CollectionAssert.Contains(helperTypes, nameof(VirtualizationInterpreter));
            CollectionAssert.Contains(helperTypes, nameof(VmOp));

            var danglingTypeRef = module.GetTypeRefs().FirstOrDefault(tr =>
                tr.Namespace == "yetAnotherObfuscator" &&
                (tr.Name == nameof(VirtualizationInterpreter) || tr.Name == nameof(VmOp)) &&
                tr.ResolutionScope is AssemblyRef);
            Assert.IsNull(danglingTypeRef, "Helper type references must resolve within the target module.");
        }
    }
}

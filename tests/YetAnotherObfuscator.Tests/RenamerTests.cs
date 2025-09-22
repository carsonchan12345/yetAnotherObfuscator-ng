using System.Linq;
using System.Reflection;
using dnlib.DotNet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using yetAnotherObfuscator;

namespace YetAnotherObfuscator.Tests
{
    [TestClass]
    public class RenamerTests
    {
        [TestMethod]
        public void SymbolRenamer_LeavesVirtualMembersIntact()
        {
            var assemblyPath = TestAssemblyFactory.CompileSampleAssembly();

            var assembly = Assembly.UnsafeLoadFrom(assemblyPath);
            using ModuleDefMD module = ModuleDefMD.Load(assemblyPath);

            var type = module.Types.First(t => t.Name == "HelloCommand");
            var nonVirtualMethod = type.Methods.First(m => m.Name == "NonVirtual");
            var virtualMethod = type.Methods.First(m => m.Name == "Execute");
            var field = type.Fields.First(f => f.Name == "MutableField");
            var externalType = module.Types.First(t => t.Name == "ExternalType");

            string originalNamespace = type.Namespace?.String ?? string.Empty;
            string originalExternalNamespace = externalType.Namespace?.String ?? string.Empty;
            string originalTypeName = type.Name;
            string originalNonVirtualName = nonVirtualMethod.Name;
            string originalVirtualName = virtualMethod.Name;
            string originalFieldName = field.Name;

            ChangeMethodsName.Fire(module, assembly);

            Assert.AreNotEqual(originalNamespace, type.Namespace?.String ?? string.Empty, "App namespace should be obfuscated");
            Assert.AreNotEqual(originalTypeName, type.Name, "Type name should be obfuscated");
            Assert.AreNotEqual(originalNonVirtualName, nonVirtualMethod.Name, "Non-virtual method should be obfuscated");
            Assert.AreNotEqual(originalFieldName, field.Name, "Field name should be obfuscated");
            Assert.AreEqual(originalVirtualName, virtualMethod.Name, "Virtual override must keep original name");
            Assert.AreNotEqual(originalExternalNamespace, externalType.Namespace?.String ?? string.Empty, "External namespaces should also be obfuscated");
        }
    }
}

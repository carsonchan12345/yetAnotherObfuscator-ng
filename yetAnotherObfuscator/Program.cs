using System;
using System.Collections.Generic;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnlib.DotNet.Writer;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace yetAnotherObfuscator
{
    class Program
    {
        public static string path = "";
        public static string obf_path = "";
        public static bool optControlFlow = false;
        public static bool optStrings = true;
        public static bool optRename = true;
        public static bool optScrubMetadata = false;
        public static bool optConstants = false;
        public static bool optResources = false;
        public static bool optVariables = true;
        public static bool optVirtualize = false;
        public static bool optArithmetic = false;
        public static bool optFakeEh = false;
        public static ControlFlow.ControlFlowOptions cfOptions = new ControlFlow.ControlFlowOptions();
        public static bool cfOptionsExplicit = false;
        static void Main(string[] args){
            HelpPage(args);

            Assembly Default_Assembly;
            Default_Assembly = System.Reflection.Assembly.UnsafeLoadFrom(path);
            ModuleDefMD Module = ModuleDefMD.Load(path);
            AssemblyDef Assembly = Module.Assembly;
            
            var obfuscationOptions = new ObfuscationOptions
            {
                EncryptStrings = optStrings,
                Rename = optRename,
                ScrubMetadata = optScrubMetadata,
                Variables = optVariables,
                Virtualize = optVirtualize,
                Constants = optConstants,
                Arithmetic = optArithmetic,
                FakeEh = optFakeEh,
                Resources = optResources,
                ControlFlow = optControlFlow,
                ControlFlowOptions = new ControlFlow.ControlFlowOptions
                {
                    UseOpaquePredicates = cfOptions.UseOpaquePredicates,
                    UseBlockSplitting = cfOptions.UseBlockSplitting,
                    UseBranchRewrite = cfOptions.UseBranchRewrite,
                    UseExceptionDispatcher = cfOptions.UseExceptionDispatcher
                }
            };

            ObfuscationPipeline.Apply(Module, Default_Assembly, obfuscationOptions);

            Console.WriteLine("[+] Saving the obfuscated file");
            SaveToFile(Module, path);

            Console.WriteLine("[+] Changing exe GUID if it exists");
            ChangeGUID(Default_Assembly);

            Console.WriteLine("[+] All done, the obfuscated exe in: " + obf_path);
            Console.Read();
        }
        static void HelpPage(string[] args) {
            Console.WriteLine(@"  __    __  ______  _____       ");
            Console.WriteLine(@" /\ \  /\ \/\  _  \/\  __`\     ");
            Console.WriteLine(@" \ `\`\\/'/\ \ \L\ \ \ \/\ \    ");
            Console.WriteLine(@"  `\ `\ /'  \ \  __ \ \ \ \ \   ");
            Console.WriteLine(@"    `\ \ \   \ \ \/\ \ \ \_\ \  ");
            Console.WriteLine(@"      \ \_\   \ \_\ \_\ \_____\ ");
            Console.WriteLine(@"       \/_/    \/_/\/_/\/_____/ ");
            Console.WriteLine("Usage: yetAnotherObfuscator <path> [--control-flow] [--cf-...] [--const] [--resources] [--virtualize] [--arith] [--fake-eh] [--scrub-metadata] [--no-scrub-metadata] [--no-variables] [--no-strings] [--no-rename]");

            cfOptions = new ControlFlow.ControlFlowOptions();
            cfOptionsExplicit = false;
            optControlFlow = false;
            optConstants = false;
            optResources = false;
            optVariables = true;
            optVirtualize = false;
            optArithmetic = false;
            optFakeEh = false;
            optScrubMetadata = false;

            if (args != null && args.Length > 0) {
                foreach (var a in args) {
                    if (System.IO.File.Exists(a)) {
                        path = a;
                        continue;
                    }
                    var flag = a?.Trim().ToLowerInvariant();
                    if (flag == "--control-flow" || flag == "--cf") optControlFlow = true;
                    else if (flag == "--cf-opaque") { optControlFlow = true; cfOptions.UseOpaquePredicates = true; cfOptionsExplicit = true; }
                    else if (flag == "--cf-split") { optControlFlow = true; cfOptions.UseBlockSplitting = true; cfOptionsExplicit = true; }
                    else if (flag == "--cf-branch") { optControlFlow = true; cfOptions.UseBranchRewrite = true; cfOptionsExplicit = true; }
                    else if (flag == "--cf-exception") { optControlFlow = true; cfOptions.UseExceptionDispatcher = true; cfOptionsExplicit = true; }
                    else if (flag == "--cf-all") { optControlFlow = true; cfOptionsExplicit = true; EnableAllControlFlowOptions(); }
                    else if (flag == "--const" || flag == "--constants") optConstants = true;
                    else if (flag == "--resources") optResources = true;
                    else if (flag == "--virtualize" || flag == "--vm") optVirtualize = true;
                    else if (flag == "--arith") optArithmetic = true;
                    else if (flag == "--fake-eh" || flag == "--fakeeh") optFakeEh = true;
                    else if (flag == "--scrub-metadata") optScrubMetadata = true;
                    else if (flag == "--no-scrub-metadata") optScrubMetadata = false;
                    else if (flag == "--no-strings") optStrings = false;
                    else if (flag == "--no-rename") { optRename = false; optVariables = false; optScrubMetadata = false; }
                    else if (flag == "--no-arith") optArithmetic = false;
                    else if (flag == "--no-fake-eh" || flag == "--no-fakeeh") optFakeEh = false;
                    else if (flag == "--no-variables") optVariables = false;
                    else if (flag == "--variables") optVariables = true;
                    else if (flag == "--no-virtualize") optVirtualize = false;
                }
            }
            if (optControlFlow && !cfOptionsExplicit)
                EnableAllControlFlowOptions();
            if (string.IsNullOrWhiteSpace(path)) {
                do {
                    Console.Write("Enter exe path: ");
                    path = Console.ReadLine().Trim();

                } while (path.Length == 0 );
            }
            if (! File.Exists(path)) {
                Console.WriteLine("[-] the path '" + path + "' does not exists");
                System.Environment.Exit(1);
            }
            
            obf_path = path + "._obf.exe";
            Console.WriteLine("[+] Working on: " + path);
            string cfStatus = optControlFlow ? "on (" + ControlFlow.Describe(cfOptions) + ")" : "off";
            Console.WriteLine("[+] Options: strings=" + (optStrings?"on":"off") + ", rename=" + (optRename?"on":"off") + ", scrub-metadata=" + (optScrubMetadata?"on":"off") + ", variables=" + (optVariables?"on":"off") + ", constants=" + (optConstants?"on":"off") + ", resources=" + (optResources?"on":"off") + ", arithmetic=" + (optArithmetic?"on":"off") + ", fake-eh=" + (optFakeEh?"on":"off") + ", virtualize=" + (optVirtualize?"on":"off") + ", control-flow=" + cfStatus);

        }

        static void EnableAllControlFlowOptions() {
            cfOptions.UseOpaquePredicates = true;
            cfOptions.UseBlockSplitting = true;
            cfOptions.UseBranchRewrite = true;
            cfOptions.UseExceptionDispatcher = true;
        }

        static void SaveToFile(ModuleDefMD moduleDef, string path) {
            ModuleWriterOptions moduleWriterOption = new ModuleWriterOptions(moduleDef);
            moduleWriterOption.Logger = DummyLogger.NoThrowInstance;
            moduleDef.Write(obf_path, moduleWriterOption);
        }

        static public void ChangeGUID(Assembly Default_Assembly) {
            try {
                var curr_GUID = (Default_Assembly.GetCustomAttributes(typeof(GuidAttribute), true).FirstOrDefault() as GuidAttribute).Value;
                byte[] data = File.ReadAllBytes(obf_path);
                byte[] new_guid = Guid.NewGuid().ToByteArray();
            
                List<int> positions = SearchBytePattern(Encoding.ASCII.GetBytes(curr_GUID), data);
                foreach (var item in positions) {
                    using (Stream stream = File.Open(obf_path, FileMode.Open)) {
                        stream.Position = item;
                        stream.Write(new_guid, 0, new_guid.Length);
                    }
                }
            }
            catch {
                Console.WriteLine("[-] GUID not found");
            }
        }
       
        static public List<int> SearchBytePattern(byte[] pattern, byte[] bytes) {
            List<int> positions = new List<int>();
            int patternLength = pattern.Length;
            int totalLength = bytes.Length;
            byte firstMatchByte = pattern[0];
            for (int i = 0; i < totalLength; i++) {
                if (firstMatchByte == bytes[i] && totalLength - i >= patternLength) {
                    byte[] match = new byte[patternLength];
                    Array.Copy(bytes, i, match, 0, patternLength);
                    if (match.SequenceEqual<byte>(pattern)) {
                        positions.Add(i);
                        i += patternLength - 1;
                    }
                }
            }
            return positions;
        }
    }
}
    


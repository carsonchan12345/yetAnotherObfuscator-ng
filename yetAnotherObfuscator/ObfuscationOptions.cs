using System;

namespace yetAnotherObfuscator
{
    internal sealed class ObfuscationOptions
    {
        public bool EncryptStrings { get; set; }
        public bool Rename { get; set; }
        public bool ScrubMetadata { get; set; }
        public bool Variables { get; set; }
        public bool Virtualize { get; set; }
        public bool Constants { get; set; }
        public bool Arithmetic { get; set; }
        public bool FakeEh { get; set; }
        public bool Resources { get; set; }
        public bool ControlFlow { get; set; }
        public ControlFlow.ControlFlowOptions ControlFlowOptions { get; set; } = new ControlFlow.ControlFlowOptions();

        public static ObfuscationOptions FromDefaults()
        {
            return new ObfuscationOptions
            {
                EncryptStrings = true,
                Rename = true,
                ScrubMetadata = false,
                Variables = true,
                Virtualize = false,
                Constants = false,
                Arithmetic = false,
                FakeEh = false,
                Resources = false,
                ControlFlow = false,
                ControlFlowOptions = new ControlFlow.ControlFlowOptions()
            };
        }

        public ObfuscationOptions Clone()
        {
            return new ObfuscationOptions
            {
                EncryptStrings = EncryptStrings,
                Rename = Rename,
                ScrubMetadata = ScrubMetadata,
                Variables = Variables,
                Virtualize = Virtualize,
                Constants = Constants,
                Arithmetic = Arithmetic,
                FakeEh = FakeEh,
                Resources = Resources,
                ControlFlow = ControlFlow,
                ControlFlowOptions = new ControlFlow.ControlFlowOptions
                {
                    UseOpaquePredicates = ControlFlowOptions?.UseOpaquePredicates ?? false,
                    UseBlockSplitting = ControlFlowOptions?.UseBlockSplitting ?? false,
                    UseBranchRewrite = ControlFlowOptions?.UseBranchRewrite ?? false,
                    UseExceptionDispatcher = ControlFlowOptions?.UseExceptionDispatcher ?? false
                }
            };
        }
    }
}

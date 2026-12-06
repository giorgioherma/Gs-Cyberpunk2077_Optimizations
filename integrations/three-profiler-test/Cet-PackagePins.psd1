@{
    Current = @{
        SourceCommit = 'b1fd08a55bedb9114ea9a8e11428ae1e95ec3fc3'
        RunId = 46587662776
        ProfilerArtifactId = 15458147108
        ResolverArtifactId = 15457772907
        NativeFileName = 'G-Engine.dll'
        NativeGamePath = 'red4ext/plugins/G-NativeRuntime/G-Engine.dll'
        NativeManifestPath = 'red4ext/plugins/G-NativeRuntime/G-Native.locations'
        OwnerNativeSha256 = 'c38ba2acd067f2b4b35e198bee657e17fd6e416aa7975f25e6d3ae682abf9a3c'
        NativeSourceCommit = '8720c5234a4e347ac237a2684bffba7b7a093cbe'
        NativeRunId = 46376850877
        NativeArtifactId = 15356638379
        NativeSha256 = 'dcac93d1ea1cc06b02d0fcc26a50074301eb8781e4e723080a6494d183ee33d5'
    }
    # Explicit CP2.5 package profile. Preparation is permitted before the
    # final integrated-package gate; Current is never a fallback.
    Cp25 = @{
        TargetGame = '2.5'
        GameFileVersion = '3.0.88.46235'
        GameExecutableSha256 = 'd36e74c47592e9c656ae250078cb40b2be63c782af5bfbeff2280d43e653fab4'
        CetVersion = '1.38.1'
        CetOfficialSha256 = 'f0acdad154bd0033583e0f6e675ea18b4bdb60cda28133d792a4674e6d7f228a'
        CetOfficialArchiveUrl = 'https://github.com/maximegmd/CyberEngineTweaks/releases/download/v1.38.1/cet_1_38_1.zip'
        CetOfficialArchiveSha256 = '2e52be4ed431fad787e64ecbf75db346b4224577d2b89894912bc3f159020e73'
        # Exact central producer; D3 corrected-profiler parity CI verified.
        CetNativeBranch = 'dev/cp25-compatibility'
        CetNativeSource = '03cb4e71c5c2ff0d6683bfd6fbccf13f806a9e2f'
        CetNativeWorkflow = '.github/workflows/cp25-native.yml'
        CetNativeRun = 47342589062
        CetNativeArtifact = 15846272929
        CetNativeArtifactName = 'GCET-CP25-GCO-native-03cb4e71c5c2ff0d6683bfd6fbccf13f806a9e2f'
        CetNativeArchiveSha256 = '9c9c6eff86484121f5d7ca5f9cdaf9541c593b9a9cbb3f7593fbcd1a187504da'
        CetNativeDllSha256 = 'ed5a33c84d7747c37b926d669c1cdce7eb30abcb8293c7609e7aa3999a950e7d'
        CetNativeEvidenceArtifact = 15846522822
        CetNativeEvidenceArchiveSha256 = 'e782aff66c7059776a257c06eef5ea4822d7c4459a392e7daa76a9c069bc1a81'
        # Archive digest is NOT the inner DLL hash. Verify extracted bytes/provenance before admission.
        CentralImportCommit = '43aa2c41580844f8f7bfa243797e53eb0b03154a'
        CetLocalSourcePath = 'components/cet'
        GrspLocalSourcePath = 'components/grsp'
        EngineLocalSourcePath = 'components/cet/native-static-locations'
        RedruntimeLocalSourcePath = 'components/redruntime'
        GrspNativeBranch = 'dev/cp25-compatibility'
        GrspNativeSource = 'b426611088b49ce00364c2a429d82f2e3fcc7f05'
        GrspNativeWorkflow = '.github/workflows/cp25-grsp-native.yml'
        GrspNativeRun = 47273132382
        GrspNativeArtifact = 15812547756
        GrspNativeArtifactName = 'GRSP-CP25-EXPERIMENTAL-b426611088b49ce00364c2a429d82f2e3fcc7f05'
        GrspNativeArchiveSha256 = '51513ff046424a456f21d6d79a964db27559280e585fbd58e038aba07b92f429'
        GrspNativeDllSha256 = 'cb4f15a82bedb63500797401ee5a3c5fac03960bb1169bc8f5d92a5dac911b55'
        AddressMapSha256 = 'eab304f38074145ab5ef53e2aa741576ba00674138761fafff23252005948fd4'
        Red4extVersion = '1.31.0'
        RedscriptVersion = '0.5.32'
        SccExeSha256 = 'f7bf0a5a0986aec61d360ae79a3e957b8e21c0781309193a2a056c7bde0e90bc'
        SccLibrarySha256 = '114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09'
        # Compiled candidate identity is not runtime admission.
        EngineNativeBranch = 'dev/cp25-compatibility'
        EngineNativeSource = 'ff5cd2a37f551b52381bddf4a7d4c145aeccdf2a'
        EngineNativeWorkflow = '.github/workflows/cp25-native.yml'
        EngineNativeRun = 47678831980
        EngineNativeArtifact = 15999364579
        EngineNativeArtifactName = 'GCO-CP25-G-Engine-SDK-candidate-ff5cd2a37f551b52381bddf4a7d4c145aeccdf2a'
        EngineNativeArchiveSha256 = '27374756e8edd8a29704357417c46ab4c1acb7b83f18ed06b49f43ac9c3b0948'
        EngineNativeDllSha256 = '228b2046c60a08c774f7faf7b49bd874a661103e65284b05b881429862a25a5a'
        EngineSdkCommit = '0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e'
        # Admission to the development package only. The game still has to
        # pass the cold relocation gates and integrated runtime validation.
        EngineNativeAdmission = 'admitted'
        EngineAdmissionEvidence = 'D3 ff5cd2a; SDK CI 47678831980 GREEN 10/10; exact official and corrected-profiler mapped admission and full eight-site transaction, rollback and restoration; engineering development snapshot only'
        EngineDispatchAdmission = 'refused'
        EngineDispatchEvidence = 'Both exact CP2.5 binaries supported by compiled dispatch gates; evidence CI 47678459135 and SDK CI 47678831980. PrivateDispatchAdmission remains the conservative live-certification field, not a binary capability switch. Actual game runtime certification deferred; safe stock/Lua fallback retained on identity or runtime refusal.'
        # Reuse the exact owner-verified controller artifact rather than rebuilding.
        ControllerNativeBranch = 'dev/cp25-compatibility'
        ControllerNativeSource = 'd56579af332b0c39cc2c872598720880b0f62741'
        ControllerNativeWorkflow = '.github/workflows/cp25-native.yml'
        ControllerNativeRun = 47473764459
        ControllerNativeArtifact = 15912314136
        ControllerNativeArtifactName = 'GCO-CP25-G-Controller-d56579af332b0c39cc2c872598720880b0f62741'
        ControllerNativeArchiveSha256 = 'b14cd1dffdda6c80b2f287da0e2bf8c0a81949f3c36482cfacca9af9d1b0e838'
        ControllerNativeDllSha256 = '608abe63fc207021c49c9d727cf6e21145fa192d570982c11943e47d8bd58396'
        ReadyForIntegratedPackage = $false
    }
}

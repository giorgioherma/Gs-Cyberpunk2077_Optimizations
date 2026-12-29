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
        CetNativeSource = 'd4a27a6d727f7beb0a2dedbc5e16a3c771408482'
        CetNativeWorkflow = '.github/workflows/cp25-native.yml'
        CetNativeRun = 52611782345
        CetNativeArtifact = 18184576393
        CetNativeArtifactName = 'GCET-CP25-GCO-native-d4a27a6d727f7beb0a2dedbc5e16a3c771408482'
        CetNativeArchiveSha256 = 'f7cfbabafae768c01e69da8ca3bfe96ad7d8cc5258f0487c2150873d5e2c978e'
        CetNativeDllSha256 = 'e7ef15c1f90c4492d69d309b34681d2e0e12f0bb653c6a04f036d9ce4cd0ba1b'
        CetNativeEvidenceArtifact = 18184701034
        CetNativeEvidenceArchiveSha256 = 'f239294e7956eef36e5486e7aca4f0086667acf702d196c34019f674d39b5900'
        # Archive digest is NOT the inner DLL hash. Verify extracted bytes/provenance before admission.
        CentralImportCommit = '43aa2c41580844f8f7bfa243797e53eb0b03154a'
        CetLocalSourcePath = 'components/cet'
        GrspLocalSourcePath = 'components/grsp'
        EngineLocalSourcePath = 'components/cet/native-static-locations'
        RedruntimeLocalSourcePath = 'components/redruntime'
        GrspNativeBranch = 'dev/cp25-compatibility'
        GrspNativeSource = '097b63e6afd92b0840b66fd85f28413817deeeaf'
        GrspNativeWorkflow = '.github/workflows/cp25-native.yml'
        GrspNativeRun = 52602498104
        GrspNativeArtifact = 18180023124
        GrspNativeArtifactName = 'GRSP-CP25-097b63e6afd92b0840b66fd85f28413817deeeaf'
        GrspNativeArchiveSha256 = '4781148f713f2a5f5a6bdc27e893a4907bfbf18e1baed180bb237ea2e1e6c362'
        GrspNativeDllSha256 = '1f279656dabf18a63a0018e1b37a347e48a37e780efe1bd0b329d4c8a7f721e0'
        AddressMapSha256 = 'eab304f38074145ab5ef53e2aa741576ba00674138761fafff23252005948fd4'
        Red4extVersion = '1.31.0'
        RedscriptVersion = '0.5.32'
        SccExeSha256 = 'f7bf0a5a0986aec61d360ae79a3e957b8e21c0781309193a2a056c7bde0e90bc'
        SccLibrarySha256 = '114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09'
        # Compiled candidate identity is not runtime admission.
        EngineNativeBranch = 'dev/cp25-compatibility'
        EngineNativeSource = '3cf585131360bd7edbb79576661bfb0e740c9136'
        EngineNativeWorkflow = '.github/workflows/cp25-native.yml'
        EngineNativeRun = 52616390067
        EngineNativeArtifact = 18185341594
        EngineNativeArtifactName = 'GCO-CP25-G-Engine-SDK-candidate-3cf585131360bd7edbb79576661bfb0e740c9136'
        EngineNativeArchiveSha256 = '0c73586987fd9f8727b08d4edfdbd01782e5f8b6f0b699bd8986c98316db9bee'
        EngineNativeDllSha256 = '668bfb147eaf41799849086eba33260c4a2567411877f12ae79245792b026cf4'
        EngineSdkCommit = '0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e'
        # Admission to the development package only. The game still has to
        # pass the cold relocation gates and integrated runtime validation.
        EngineNativeAdmission = 'admitted'
        EngineAdmissionEvidence = 'PDB-matched corrected CET profiler run 52616062963 GREEN (dispatch evidence and exact-image Windows unwind/transaction); SDK run 52616390067 GREEN; artifact 18185341594, archive SHA-256 0c73586987fd9f8727b08d4edfdbd01782e5f8b6f0b699bd8986c98316db9bee, G-Engine.dll SHA-256 668bfb147eaf41799849086eba33260c4a2567411877f12ae79245792b026cf4; CP2.5/RED4ext 1.31.0; development snapshot only, live runtime validation pending'
        EngineDispatchAdmission = 'refused'
        EngineDispatchEvidence = 'Both exact CP2.5 binaries supported by compiled dispatch gates; corrected-profiler PE/PDB evidence and Windows exact-image transaction/unwind regression GREEN in native run 52616062963; SDK candidate run 52616390067 GREEN. PrivateDispatchAdmission remains the conservative live-certification field, not a binary capability switch. Actual game runtime certification deferred; safe stock/Lua fallback retained on identity or runtime refusal.'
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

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
        # Exact central producer; retain the matched PE/PDB candidate for D3.
        CetNativeBranch = 'dev/cp25-compatibility'
        CetNativeSource = '44efaeb52800fee229ac4755b5f8c3a3adcf3602'
        CetNativeWorkflow = '.github/workflows/cp25-cet-native.yml'
        CetNativeRun = 47218499873
        CetNativeArtifact = 15782580966
        CetNativeArtifactName = 'GCET-CP25-GCO-native-44efaeb52800fee229ac4755b5f8c3a3adcf3602'
        CetNativeArchiveSha256 = '8904220a1bcfad5c45fb07c2a81123df1db42269a66ddbcacfc0f67da7b5378c'
        CetNativeDllSha256 = '474ece2ad74d525f8947d8216a581c2dff865bc845a8783355f857ff9edac318'
        CetNativeEvidenceArtifact = 15782805564
        CetNativeEvidenceArchiveSha256 = 'c0c8860ef59e154f51d0bfc3ee80b3448656a4406dff881fe70a6848e65a0352'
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
        EngineNativeSource = 'b426611088b49ce00364c2a429d82f2e3fcc7f05'
        EngineNativeWorkflow = '.github/workflows/cp25-engine-sdk.yml'
        EngineNativeRun = 47273132349
        EngineNativeArtifact = 15812755221
        EngineNativeArtifactName = 'GCO-CP25-G-Engine-SDK-candidate-b426611088b49ce00364c2a429d82f2e3fcc7f05'
        EngineNativeArchiveSha256 = '0ad06a23d0f4684dd56708a2eb5c07734b19232c3f3871170401c7191aa50971'
        EngineNativeDllSha256 = 'c934d8f77b7e8449fae7a40297f1d2257684dbafef39268b1772ec41830ceaf0'
        EngineSdkCommit = '0f5eba42a4cf3a1161ad3de0b4ed6f1901ec169e'
        EngineNativeAdmission = 'pending'
        EngineAdmissionEvidence = ''
        ReadyForIntegratedPackage = $false
    }
}

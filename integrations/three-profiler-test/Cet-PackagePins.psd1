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
    # Staging evidence only. Existing Build-Test.ps1 uses Current.
    # CP2.5 packaging must explicitly consume the complete profile; never
    # substitute Current for missing 2.5 native/Resolver inputs.
    Cp25 = @{
        TargetGame = '2.5'
        GameFileVersion = '3.0.88.46235'
        GameExecutableSha256 = 'd36e74c47592e9c656ae250078cb40b2be63c782af5bfbeff2280d43e653fab4'
        CetVersion = '1.38.1'
        CetOfficialSha256 = 'f0acdad154bd0033583e0f6e675ea18b4bdb60cda28133d792a4674e6d7f228a'
        CetOfficialArchiveUrl = 'https://github.com/maximegmd/CyberEngineTweaks/releases/download/v1.38.1/cet_1_38_1.zip'
        CetOfficialArchiveSha256 = '2e52be4ed431fad787e64ecbf75db346b4224577d2b89894912bc3f159020e73'
        CetOwnerBranch = 'dev/cp25-gco-profiler'
        CetOwnerSource = '0bee73aa31f1e4f5b68cf6cdf228d26d0c90ae96'
        CetNativeRun = 46802161939
        CetNativeArtifact = 15568545267
        CetNativeArtifactName = 'GCET-CP25-GCO-native-0bee73aa31f1e4f5b68cf6cdf228d26d0c90ae96'
        CetNativeArchiveSha256 = 'a35db665567af66b5e447dddfaaf21260078486016dc2898a6e96855169a050e'
        CetNativeDllSha256 = 'e27a7eac0000b3c832e2dc62771577b10318dd8efd092a520859746640bb9b7b'
        # Archive digest is NOT the inner DLL hash. Verify extracted bytes/provenance before admission.
        CentralImportCommit = '43aa2c41580844f8f7bfa243797e53eb0b03154a'
        CetLocalSourcePath = 'components/cet'
        GrspLocalSourcePath = 'components/grsp'
        EngineLocalSourcePath = 'components/cet/native-static-locations'
        RedruntimeLocalSourcePath = 'components/redruntime'
        GrspManagerBranch = 'dev/cp25-native-port'
        GrspManagerSource = '07d30b401cdf30660db9230a13c64affeea2c623'
        GrspNativeSource = '78b7a041022189079acc75c30f4cb0d09606e5a2'
        GrspNativeRun = 46671245330
        GrspNativeArtifact = 15502940319
        GrspNativeArtifactName = 'GRSP-CP25-EXPERIMENTAL-78b7a041022189079acc75c30f4cb0d09606e5a2'
        GrspNativeArchiveSha256 = 'de6bcdd0906e9e5129ad8a09f267c0c51b1814d62badf9f82ea298b086ada15c'
        GrspNativeDllSha256 = '5cc9d84a28f3248c8839a28b5c37a4012554e771a91e23c7f833bb9141c14fcb'
        Red4extVersion = '1.31.0'
        RedscriptVersion = '0.5.32'
        # G-Engine 2.5 and optional REDruntime owner payloads not yet admitted.
        ReadyForIntegratedPackage = $false
    }
}

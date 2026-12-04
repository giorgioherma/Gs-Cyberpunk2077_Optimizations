set -eo pipefail
sudo apt-get update -qq
sudo apt-get install -y -qq lua5.4
lua5.4 native-static-locations/tests/CETStaticLocationConsumerTests.lua
lua5.4 native-static-locations/tests/CETNativeJobGateTests.lua
lua5.4 native-static-locations/tests/CETAnchorSetGateTests.lua
lua5.4 native-static-locations/tests/CETNativeWakeHostTests.lua
lua5.4 native-static-locations/tests/CETSourceAnchorLifecycleTests.lua
lua5.4 native-static-locations/tests/CETSourceWakeBindingTests.lua
lua5.4 native-static-locations/tests/CETNativeJobRetirementTests.lua
lua5.4 native-static-locations/tests/CETNativeWakeBootstrapTests.lua
lua5.4 native-static-locations/tests/CETLookupCacheModEntryTests.lua
lua5.4 native-static-locations/tests/LegacyR4NativeCacheBridgeTests.lua
lua5.4 native-static-locations/tests/CETPlayerSnapshotHubTests.lua
lua5.4 native-static-locations/tests/CETPlayerSnapshotAutoTests.lua

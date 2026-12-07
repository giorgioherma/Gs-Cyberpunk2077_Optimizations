# CP2.31 G-Controller ABI checkpoint (2026-12-07)

Source port of the CP2.5 eight-second gate, not a second dormancy implementation. Stock executable supplied by owner: 59,945,608 bytes, SHA-256 a7de82945c03e041fc7339fcf9066224d98db2f5d80fea50f7947bb350a60991. No executable distributed.

- Worker 0x29221c, locked append call 0x2922fa -> 0x292970, return 0x2922ff. Append stride 0x40 (shift 6), constructor 0xd0ef4c and PS constructor 0x21aebbc store kind +0x18, device +0x20, slot +0x28. Key/action/value +0/+4/+8; axes 152–155 in both producers. Record tail opaque; all forwarded original bytes retained.
- XInput producer 0x2923c8, call 0x29240b, return 0x292411, IAT 0x2a8ddd0, XINPUT9_1_0.dll!XInputGetState. PS call 0x21aef80 -> 0x1a289b0, return 0x21aef85; complete 0x78 packet and decoder fields unchanged.
- CP2.31 SDK f9ad5334362a8a0815baf58f47615697485feb52. Only ABI, exact admission and runtime target adapted; donor state machine and tests retained. Candidate source, **not yet Windows-built or package-admitted**. No 1.2.7 release changes. Final 1.2.8 requires Windows build, corrected profiler native admission and full package CI.

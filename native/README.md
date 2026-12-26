# Native Dependencies

The SAPI adapters and host are built with C++17 and the Windows SDK. CMake builds
the adapter matching the selected target architecture. A 64-bit build also
builds the host and the .NET Framework settings application. Build the adapter
again for x86. The x64 package distributes both DLLs beside the x64 host and
manager.
LLVM-MinGW builds need `SAPI_DDK_INCLUDE` pointing to the Windows SDK's `um`
folder containing `sapiddk.h`; only that header is copied into the build tree,
avoiding incompatible mixed Windows SDK/MinGW foundational headers.

Phonon SAPI 2.0.1 uses the same Windows x64 Phonon C runtime as
[Phonon NVDA 2.0.0](https://github.com/OnjLouis/phononNVDA/tree/v2.0.0/native).
Use the pinned upstream revision and Windows patch listed for that tag.
Distribute the matching `ptts_ffi.dll`, `libunwind.dll`, and dependency
notices under the documented package locations. Do not use the older
SAPI runtime for optional language packs: it rejects their language codes.
For builds with updated English reading, apply `ptts-english-reading.patch`
after the other native patches, then `ptts-british-english.patch` and
`ptts-english-cardinals.patch`, or use the matching tested NVDA runtime.
After the English rules, apply `ptts-upstream-english-482.patch` followed by
`ptts-upstream-english-482-order.patch`. These match the NVDA backport of
[Gradium PR 482](https://github.com/gradium-ai/xn-ptts/pull/482)
(MIT OR Apache-2.0), with local cardinal ordering preserved.
Apply `ptts-upstream-english-487-489.patch` and then
`ptts-desktop-notation.patch` for the English reading changes in 2.0.13.
Apply `ptts-upstream-ar-fr-0.10.2.patch` after `ptts-desktop-notation.patch`.
It ports Gradium's [Arabic names](https://github.com/gradium-ai/xn-ptts/pull/500)
and [French readings](https://github.com/gradium-ai/xn-ptts/pull/508)
[updates](https://github.com/gradium-ai/xn-ptts/pull/512) from xn-ptts
0.10.2 (MIT OR Apache-2.0). Keep the existing runtime and model files.
The Arabic rule names an isolated letter but leaves marked input intact
for the screen reader's spelling prompts. Run the Arabic and French
preprocessing tests as well as the existing English and language checks.

Run the contextual reading and sterling tests before packaging both CPUs.
The existing UK English SAPI tokens select the regional normalization
profile, including contextual cardinals and British thousands. No voice
token changes are needed.
The Windows installer registers one read-only imported voice enumerator in
each registry view; individual imports do not write machine-wide registrations.

CMake retrieves exactly two Sonic source files from revision
`b93885dcb70aae50c6f76b0fe4e0868f029a077e` and verifies their SHA-256 hashes.
Sonic is Apache-2.0; retain its original licence and notices. Application and
adapter source is GPL-3.0-or-later, which permits this combination.

Model and voice data are not included in the source repository. Obtain them
under their original terms, not from a live application's profile. The runtime
needs the multilingual configuration, tokenizer and original float model under
`model`, and the catalogue's named speaker tensors under `model/voices`.
Do not ship a different checkpoint with this configuration. The package's
`voices.json` records stable token IDs, voice names, spoken language and SAPI
language IDs. Unknown character-voice gender stays unspecified rather than guessed.

The host exchanges bounded binary frames with its parent; it never opens an
audio device. The SAPI adapters own a cancellation event and a kill-on-close
job, inherit only the necessary handles, discard cancelled frames, and keep the
native handle on its owning host thread. Do not unload/free it during synthesis.
No logging occurs in the audio callback.
Reading fallback can keep a second host for one selected alternate without
interrupting the main host. It uses the same cancel and output-offset path.

## Windows ARM64

Use the same pinned text rules for the ARM64 CPU runtime. Build
`PhononHost.exe` for ARM64 with `PHONON_ARM_CPU_ONLY` and ship its matching
ARM64 DLLs in `runtime`. The stock model and voice tokens stay unchanged.
Both x86 and x64 client adapters use the same host protocol and start this
native helper on ARM64; the managed settings application can remain x64.

Native ARM64 and emulated x64 COM clients share the 64-bit registration on
Windows on ARM. In the ARM64 package only, use an ARM64X forwarder for
`PhononSAPI64.dll`: forward `DllGetClassObject` and `DllCanUnloadNow` to
`PhononSapiNative.dll` for native clients and `PhononSapiX64.dll` for
emulated x64 clients. Leave the x86 registration and `PhononSAPI32.dll`
unchanged. Include both target DLLs as separate MSI components. Build the
ARM64 package as an x64 MSI with the x64 prerequisite custom action built
with `PHONON_ARM_CPU_ONLY`; it rejects installation on non-ARM64 systems.
Set `ArmPackage=1` for this package and `ArmPackage=0` for the x64 package.

## Windows Installer

The `installer` sources use WiX Toolset 6 and one fixed Program Files folder.
Compile `prerequisites.cpp` as an x64 DLL, linking `msi`, `advapi32` and `rstrtmgr`.
With LLVM-MinGW, copy only the Windows SDK's `RestartManager.h` into a separate
include folder, as for the SAPI header above. Do not define
`PHONON_INSTALLER_TEST` in a distribution build.

Build `Package.wxs` and `Payload.wxs` with `wix build -arch x64`. Define
`ProductName=Phonon SAPI`, `Version`, a version-specific `ProductCode`,
`UpgradeCode={7688E43D-5355-50FC-AFF3-541E76F34049}`, `Scope=perMachine`,
`RegistryRoot=HKLM`, empty `RegistryPrefix64` and `RegistryPrefix32`,
`PayloadRoot` pointing to the fresh payload, `Checker` pointing to the compiled
prerequisite DLL, and `TestMode=0`. Keep existing component GUIDs and the upgrade
code stable across releases. `Payload.wxs` lists the packaged files and both
registry views; update that inventory when assets or voices change.

The early safety check refuses an in-use installation rather than shutting down
speech applications. Windows Installer owns transactional replacement, rollback
and removal. Successful updates delete only their exact, validated temporary
download after Windows Installer has registered the versioned repair source.
The repair source contains only the original MSI and is removed when its product
version is uninstalled. User-downloaded installers and saved preferences are
not removed.

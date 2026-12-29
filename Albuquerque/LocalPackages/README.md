# FMOD for Unity dependency

Before opening a fresh checkout in Unity, download the official **FMOD for Unity 2.04.00** tarball from https://www.fmod.com/download and place it here as `fmodstudio20400.tgz`. Use a valid licensed copy. The package is intentionally not vendored: FMOD SDK redistribution is restricted by its license. Keep Unity Audio enabled, and follow Unity's normal valid-signature package installation policy.

Expected SHA-256 for the tarball used by the verified Windows build: `4d4ff8080710aa4f781d516e7998eb36070996e9c69725e09573037e3f9d5600`.

The manifest already points to this relative file; the game-specific banks and assets are committed. FMOD Studio authoring sources are in `../../SourceArt/Ducati848/FMODStudio/`.

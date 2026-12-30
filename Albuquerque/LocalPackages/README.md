# Optional FMOD for Unity 2.04.00

A clean checkout uses Unity Audio and the R6 recordings in
`Assets/Audio/Ducati848/Resources/Ducati848/R6`. No SDK download is required.
The game keeps Unity Audio enabled for all other vehicles and world sounds.

For licensed development with the native backend, download the official
[FMOD for Unity](https://www.fmod.com/download) package and place
`fmodstudio20400.tgz` here. Do not commit the archive. The original verified
archive had SHA-256 `4d4ff8080710aa4f781d516e7998eb36070996e9c69725e09573037e3f9d5600`.

1. Install the local tarball via Package Manager or run the editor in batch mode
   with `-executeMethod Ducati848FmodSetup.RelinkPackage` and no `-quit`.
2. After installation add the scripting define `ABQ_FMOD` for the local Windows
   profile. Let Unity recompile, then run `Ducati848FmodSetup.ConfigureBanks`.
3. Check both the audio listener and the banks using the Ducati probe. Keep the
   local package reference and scripting define out of shared defaults.

The original bank files and authoring project are preserved in
`../FMODBanks/Desktop` and `../../SourceArt/Ducati848/FMODStudio/`.

"""Bake Sound WAV masters into mono PCM game clips. Run with numpy, scipy, soundfile."""
from pathlib import Path
import numpy as np
from scipy import signal
import soundfile as sf
from uuid import uuid5, NAMESPACE_URL

ROOT = Path(__file__).resolve().parent
RES = ROOT.parents[1] / 'Albuquerque/Assets/Audio/Resources'
SR = 48000


def load(name, lo=27, hi=18000):
    path = ROOT / name.split('_')[0] / (name + '.wav')
    x, rate = sf.read(path, always_2d=True)
    assert rate == SR and path.with_suffix('.dat').is_file(), path
    filt = signal.butter(2, (lo, hi), btype='bandpass', fs=SR, output='sos')
    return signal.sosfilt(filt, x.mean(axis=1))


def cut(x, t0, t1):
    return x[round(t0*SR):round(t1*SR)].copy()


def peak(x):
    return np.max(np.abs(x))


def unit(x):
    return x / peak(x)


def edge(x, ms):
    n = round(ms*SR/1000)
    x[-n:] *= np.linspace(1, 0, n)
    x[:32] *= np.linspace(0, 1, 32)
    return x


def meta(path, template):
    side = Path(str(path)+'.meta')
    if not side.exists():
        guid = uuid5(NAMESPACE_URL, 'abq-game/'+path.relative_to(RES).as_posix()).hex
        side.write_text(f'fileFormatVersion: 2\nguid: {guid}\n'+template, newline='\n')


def export(name, data):
    assert np.isfinite(data).all() and .07 < peak(data) < .99, name
    p = RES / (name+'.wav')
    p.parent.mkdir(exist_ok=True)
    meta(p.parent, 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
    sf.write(p, data, SR, subtype='PCM_16')
    meta(p, '''AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
''')


def single(x, duration, pre=.005, threshold=.05):
    # Retain the heel or hammer transient without baking in a reaction delay.
    start = max(0, np.flatnonzero(abs(x) > peak(x)*threshold)[0]-round(pre*SR))
    return edge(x[start:start+round(duration*SR)].copy(), 36)


def steps():
    markers = dict(carpet=[.48,1.35,3.55,4.73], wood=[.18,1.18,2.30,4.58],
                   tile=[1.06,2.05,4.05,5.08], concrete=[.18,1.35,2.46,4.68],
                   asphalt=[1.52,2.6,3.67,4.8], gravel=[.34,2.37,4.32,6.36],
                   grass=[.53,2.72,3.8,4.89], metal=[1.06,2.8,4.65,5.55])
    for surface, marks in markers.items():
        src = load('Steps_'+surface, 55)
        for i, t in enumerate(marks):
            x = single(cut(src, max(t-.19,0), t+.48), .49)
            # Round off overly sharp contacts while preserving quieter textured tails.
            x = np.tanh(unit(x)*1.95)
            level = np.sqrt(np.mean(x[:SR//5]**2))
            export(f'Steps/{surface}_{i}', x * min(.46/peak(x), .072/level))


def shots():
    # The close report changes per shot. Layer on the natural return for the location.
    close = load('LCR_Report', 48)
    for room, source in [('out', 'Canyon'), ('in', 'Room')]:
        report = unit(single(load('LCR_'+source, 45), 1.58, pre=.002))
        for i, t in enumerate([0,2.60,5.24]):
            hammer = unit(single(cut(close, t, t+.5), .32, pre=.002))
            x = signal.resample_poly(report, [99,100,102][i], 100)
            x[:len(hammer)] += hammer * [.41,.35,.45][i]
            export(f'LCR/{room}_{i}', .77 * unit(edge(x, 65)))


if __name__ == '__main__':
    steps()
    shots()

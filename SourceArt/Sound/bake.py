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


def level(x, rms=.165):
    return x * min(.88/peak(x), rms/np.sqrt(np.mean(x*x)))


def seam(x, seconds=.19):
    # Pair matching phases, then overlap the tail onto the head. The last
    # sample and first sample remain immediate neighbours in the original take.
    width, scan = round(SR*seconds), round(.070*SR)
    start = x[:width]
    end = x[-width-scan:]
    scores = signal.correlate(end, start, mode='valid', method='fft')
    n = len(x) - width - scan + int(scores.argmax())
    a, b = x[:width], x[n:n+width]
    t = .5 - .5*np.cos(np.linspace(0, np.pi, width))
    # Compensate for the lower correlation of noise than of sustained tones.
    rho = np.clip(np.corrcoef(a, b)[0,1], 0, 1)
    cross = (a*t + b*(1-t)) / np.sqrt(1-2*(1-rho)*t*(1-t))
    return np.concatenate((x[width:n], cross))


def vehicle():
    def loop(name, source, t0, t1, lo=31, hi=12500, blend=None):
        raw = cut(load(source,lo,hi),t0,t1)
        if blend:
            path, start, mix = blend
            extra = load(path,lo,hi)[round(start*SR):][:len(raw)]
            raw = level(raw) + level(extra)*mix
        x = level(seam(raw))
        export('Vehicle/'+name, x)

    # Keep the original Mesa cockpit as a bed under the new close exhaust.
    loop('engine_idle','Mesa_Exhaust',3.3,5.25,24,6800,('MesaOriginal_idle',1,.67))
    loop('engine_cruise','Mesa_Throttle',.65,5.35,37,9800,('MesaOriginal_cruise',.5,.28))
    loop('engine_high','Mesa_Intake',1.1,3.98,50,11800)
    loop('el_idle','ElCamino_Pipes',2.03,4.92,36,4500,('ElCamino_Idle',3.93,.55))
    loop('el_cruise','ElCamino_High',.88,2.52,46,8500)
    loop('el_high','ElCamino_Load',.42,6.6,47,10500)
    loop('road_exterior','Vehicle_Roll',3.95,6.7,100,10000)
    loop('loose','Vehicle_Dirt',.75,2.75,135,11800)
    loop('wind','Vehicle_Wind',1.35,4.69,240,10000)
    loop('scrub','Vehicle_Skid',1.32,3.6,190,7400)
    loop('horn','Vehicle_Horn',.38,3.81,90,8500)
    loop('el_horn','ElCamino_AirHorn',.64,3.83,90,8500)

    def effect(name, src, t, end, duration, ratio=1):
        x = single(cut(load(src,45), t, end), duration, threshold=.035)
        if ratio!=1:
            x = signal.resample_poly(x, round(100*ratio), 100)
        export('Vehicle/'+name, .81*unit(edge(x, 24)))

    effect('open','Vehicle_Door',.34,1.3,.77)
    effect('close','Vehicle_Door',3,4,.72)
    effect('lock','Vehicle_Switch',.61,1.51,.74)
    effect('selector','Vehicle_Shift',1.65,2.25,.44)
    effect('land','Vehicle_Impact',0,1.4,.84)
    effect('crash','Vehicle_Impact',2.35,3.8,1.15)
    effect('relay_on','Vehicle_Relay',.4,.8,.16)
    effect('relay_off','Vehicle_Relay',.91,1.22,.16)
    effect('el_start','ElCamino_Start',.06,2.2,1.76,.81)
    # Starter release and the engine catch overlap slightly. The driving
    # controller supplies torque at 1.05 seconds.
    crank = single(cut(load('Vehicle_Ignition',55),1.45,2.7),.68)
    catch = single(cut(load('Mesa_Start',42),1.45,2.36),.48)
    rumble = level(cut(load('Mesa_Exhaust'),.55,1.21))
    x = np.zeros(round(SR*1.27))
    for src, t, gain in [(unit(crank),0,.64),(unit(catch),.43,.34),(rumble,.61,.8)]:
        pos = round(SR*t)
        x[pos:pos+len(src)] += edge(src, 120)*gain
    export('Vehicle/start', .8*unit(x))


if __name__ == '__main__':
    steps()
    shots()
    vehicle()

"""Original traversal foley derived from the game's Steps library.
No external recordings; deterministic mono PCM 48 kHz. Run from repository root.
"""
import math
import pathlib
import random
import struct
import uuid
import wave
import hashlib
import json

ROOT = pathlib.Path(__file__).resolve().parents[1]
BANK = ROOT / 'Albuquerque/Assets/Audio/Resources/Steps'
OUT = ROOT / 'Albuquerque/Assets/Game/Resources/TraversalAudio'
RATE = 48000
NAMESPACE = uuid.UUID('c3247022-e6aa-4122-a345-e67b6fba647e')
MATERIALS = {
    # Primary step, secondary contact texture, low-frequency body, decay, grit
    'concrete': ('concrete', 'asphalt', 133, .036, .17),
    'brick': ('concrete', 'gravel', 187, .025, .44),
    'stone': ('tile', 'concrete', 211, .046, .20),
    'metal': ('metal', 'metal', 316, .055, .05),
    'wood': ('wood', 'wood', 168, .053, .11),
    'earth': ('gravel', 'grass', 103, .026, .62),
}
source_cache = {}
entries = []

def read(name, variant):
    f = BANK/f'{name}_{variant}.wav'
    if f in source_cache:
        return source_cache[f]
    with wave.open(str(f)) as w:
        assert w.getnchannels() == 1 and w.getsampwidth() == 2 and w.getframerate() == RATE
        raw = w.readframes(w.getnframes())
    samples = [v / 32768 for v in struct.unpack(f'<{len(raw)//2}h', raw)]
    peak = max(abs(v) for v in samples)
    # Start just before the first rising real impulse, not at an arbitrary WAV time.
    onset = next(i for i,v in enumerate(samples) if abs(v) > peak * .105)
    onset = max(0, onset - int(.002 * RATE))
    source_cache[f] = (samples, onset)
    return samples, onset

def sample(audio, time):
    a, onset = audio
    x = onset + time * RATE
    k = int(x)
    return 0 if k < 0 or k >= len(a)-1 else a[k] + (a[k+1]-a[k]) * (x-k)

def strike(material, variant, palm):
    primary, secondary, hz, decay, grit = MATERIALS[material]
    rng = random.Random(9203 + variant*233 + list(MATERIALS).index(material)*47 + (500 if palm else 0))
    a, b = read(primary, variant), read(secondary, (variant+1)%4)
    duration = (.192 if palm else .257) + rng.uniform(-.016, .024)
    size = int(duration * RATE)
    result = []
    fast = slow = low = grain = 0
    phase = 0
    speed = rng.uniform(.91, 1.12) * (1.22 if palm else .96)
    for i in range(size):
        t = i/RATE
        v = sample(a, t*speed)
        # Split the source into a soft contact body and a short textural edge.
        fast += .26*(v-fast)
        slow += .036*(fast-slow)
        low += .004*(slow-low)
        core = slow-low
        edge = fast-slow
        g = sample(b, t*(1.16 if palm else 1.01))
        grain += .22*(g-grain)
        rough = (g-grain)*grit
        envelope = math.exp(-t*(16.5 if palm else 10.1))
        actual = (.76*core + .64*edge + .15*v + rough*.31)*envelope
        # A small, damped contact body. No implausible metallic ping on stone/brick.
        phase += 2*math.pi*hz*(1+.18*math.exp(-t*36))/RATE
        body = math.sin(phase)*math.exp(-t/decay)
        extra = math.sin(phase*(2.43 if material=='metal' else 1.74))*math.exp(-t/(decay*.52))
        body *= .023 if palm else .037
        extra *= .009 if material=='metal' else .004
        # Foot on the vertical face has a modest rubber scuff after the initial brace.
        scuff_at = .026 + variant*.008
        u = t-scuff_at
        scuff = 0.0 if u<=0 else (grain+rough)*math.sin(math.pi*min(1.0,u/.116))*math.exp(-u*5)*(0.0 if palm else .45)
        result.append((actual+body+extra+scuff)*min(1, t/.0018))
    return result, [f'Steps/{primary}_{variant}.wav',f'Steps/{secondary}_{(variant+1)%4}.wav']

def fabric(variant):
    # The non-impact tails of the supplied carpet and grass give a fine,
    # non-periodic texture. Layer them with six uneven cloth-friction strokes.
    rng=random.Random(74032+variant)
    duration=.33+variant*.023
    a,b=read('carpet',variant),read('grass',(variant+1)%4)
    bursts=[(rng.uniform(.016,.235),rng.uniform(.022,.055),rng.uniform(.30,.87)) for _ in range(6)]
    fast=slow=body=0
    result=[]
    for i in range(int(duration*RATE)):
        t=i/RATE
        n=rng.uniform(-1,1)
        fast += (n-fast)*.13
        slow += (fast-slow)*.022
        body += (slow-body)*.004
        grit=(fast-slow)*.25+(slow-body)*.27
        # Use the quieter tail, not heel impact.
        actual=.55*sample(a,.085+t*.86)+.35*sample(b,.115+t*.72)
        env=sum(amp*math.exp(-.5*((t-at)/width)**2) for at,width,amp in bursts)
        fade=min(1,t/.018)*min(1,(duration-t)/.048)
        result.append((grit*.28+actual)*env*fade)
    return result,[f'Steps/carpet_{variant}.wav',f'Steps/grass_{(variant+1)%4}.wav']

def effort(variant):
    # Quiet non-vocal exhalation, not an imitation of the actors' voices.
    rng=random.Random(15902+variant*73)
    length=.34+variant*.035
    high=middle=throat=warp=0
    result=[]
    for i in range(int(length*RATE)):
        t=i/RATE
        x=t/length
        noise=rng.uniform(-1,1)
        high += (noise-high)*(.115+(.046*math.sin(math.pi*x)))
        middle += (high-middle)*.053
        throat += (middle-throat)*.008
        warp += (noise-warp)*.0014
        # Short rising effort and long, lower tail: breath, no pitched grunt.
        env=5.8*x*(1-x)*(1-x)*min(1,t/.018)
        result.append(((high-middle)*.55+(middle-throat)*.95)*env*(1+1.9*warp))
    return result,[]

def stable_guid(path):
    return uuid.uuid5(NAMESPACE,path).hex

def write(name,samples,derived,peak):
    fade=int(.014*RATE)
    samples=[v*min(1,(len(samples)-1-i)/fade) for i,v in enumerate(samples)]
    maxv=max(max(abs(v) for v in samples),1e-8)
    y=[max(-32767,min(32767,round(v*peak/maxv*32767))) for v in samples]
    file=OUT/f'{name}.wav'
    with wave.open(str(file),'wb') as w:
        w.setparams((1,2,RATE,len(y),'NONE','not compressed'))
        w.writeframes(struct.pack(f'<{len(y)}h',*y))
    rel=file.relative_to(ROOT).as_posix()
    meta=f'''fileFormatVersion: 2
guid: {stable_guid(rel)}
AudioImporter:
  externalObjects: {{}}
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
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
'''
    pathlib.Path(str(file)+'.meta').write_text(meta,encoding='utf-8')
    entries.append({'file':rel,'sourceProjectClips':derived,'samples':len(y),'sampleRate':RATE,'sha256':hashlib.sha256(file.read_bytes()).hexdigest(),'peak':round(max(abs(v) for v in y)/32768,4),'rms':round(math.sqrt(sum(v*v for v in y)/len(y))/32768,4)})

def main():
    OUT.mkdir(parents=True,exist_ok=True)
    rel=OUT.relative_to(ROOT).as_posix()
    pathlib.Path(str(OUT)+'.meta').write_text(f'fileFormatVersion: 2\nguid: {stable_guid(rel)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n',encoding='utf-8')
    for material in MATERIALS:
        for i in range(4):
            y,derived=strike(material,i,True)
            write(f'palm_{material}_{i}',y,derived,.57)
            y,derived=strike(material,i,False)
            write(f'brace_{material}_{i}',y,derived,.62)
    for i in range(4):
        y,derived=fabric(i)
        write(f'cloth_{i}',y,derived,.39)
        y,derived=effort(i)
        write(f'effort_{i}',y,derived,.36)
    manifest={'origin':'Derived entirely from supplied project Steps recordings and original deterministic foley; no external source or asserted license.',
              'outputCount':len(entries),'output':entries}
    (ROOT/'Tools/TraversalAudioManifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
    print(f"{len(entries)} output clips; {len(set(item['sha256'] for item in entries))} distinct SHA256; {sum(item['samples'] for item in entries)/RATE:.2f} seconds total; peak {max(item['peak'] for item in entries)}")

if __name__ == '__main__':
    main()
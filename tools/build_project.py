"""Turns the raw conversion (convert.sh) into the Unity 2022.3 project for the iPhone.
usage: build_project.py <ExportedProject> <patched dlls> <movies> <output project>
Everything Unity 5 and later dropped or reads differently is rewritten here, from values, so nothing depends on Unity's old upgrade code."""
import collections, hashlib, json, os, re, shutil, struct, subprocess, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mesh_upgrade, navmesh, translate_shaders
SRC, DLLS, MOV, OUT = map(os.path.abspath, sys.argv[1:5]); PORT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NEWHEAD = '  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n'
RENAME = {'Assembly-CSharp': 'JazzGame', 'Assembly-CSharp-firstpass': 'JazzGameFirst', 'Assembly-UnityScript': 'JazzScript', 'Assembly-UnityScript-firstpass': 'JazzScriptFirst'}
KEEP_DLL = {'Elixis', 'ES2', 'poly2tri', 'SonyNP', 'SonyPS4CommonDialog', 'SonyPS4SavedGames'}
cnt = collections.Counter(); notes = collections.Counter()
rd = lambda p: open(p, encoding='utf-8', newline='').read()
def wr(p, t): os.makedirs(os.path.dirname(p), exist_ok=True); os.path.lexists(p) and os.remove(p); open(p, 'w', encoding='utf-8', newline='').write(t)
def guid_for(name): return hashlib.md5(('JazzPort/' + name).encode()).hexdigest()
def get(b, k, d='0'): m = re.search(r'^ *%s: ?(.*)$' % re.escape(k), b, re.M); return m[1] if m else d
def sub1(b, k, v): return re.sub(r'^( *%s:).*$' % re.escape(k), lambda m: m[1] + ' ' + v, b, count=1, flags=re.M)

if os.path.exists(OUT):
    if not os.path.exists(OUT + '/.jazz-build'): sys.exit(OUT + ' exists and was not made by this script')
    # Unity's own work (Library) is kept so a second import is quick
    for d in ('Assets', 'Packages', 'ProjectSettings'): shutil.rmtree(OUT + '/' + d, ignore_errors=True)
    shutil.rmtree(OUT + '/JazzNav', ignore_errors=True)
os.makedirs(OUT, exist_ok=True); open(OUT + '/.jazz-build', 'w').close()
subprocess.run(['cp', '-a', '--reflink=auto', SRC + '/Assets', OUT + '/Assets'], check=True)
A = OUT + '/Assets'

# ---- what every file is ----
kind = {}; path_of = {}
for r, _, fs in os.walk(A):
    for f in fs:
        if f.endswith('.meta') and not os.path.isdir(os.path.join(r, f[:-5])):
            g = re.search(r'^guid: (\w+)', rd(os.path.join(r, f)), re.M)[1]; p = os.path.join(r, f[:-5]); path_of[g] = p; kind[g] = os.path.splitext(p)[1].lower()
clip2d = {g for g, p in path_of.items() if kind[g] in ('.ogg', '.wav') and get(rd(p + '.meta'), '3D') == '0'}
n2, n3 = ({os.path.splitext(os.path.basename(p))[0] for g, p in path_of.items() if kind[g] in ('.ogg', '.wav') and (g in clip2d) == w} for w in (True, False))
notes['sounds that are 2D'] = len(clip2d); notes['sound names used for both 2D and 3D (treated as 3D)'] = len(n2 & n3)

# ---- plug-ins ----
def script_meta(guid): return 'fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n' % guid
def dll_meta(guid): return ('fileFormatVersion: 2\nguid: %s\nPluginImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  iconMap: {}\n  executionOrder: {}\n  defineConstraints: []\n  isPreloaded: 0\n  isOverridable: 0\n  isExplicitlyReferenced: 0\n  validateReferences: 0\n  platformData:\n'
    '  - first:\n      Any:\n    second:\n      enabled: 1\n      settings: {}\n  - first:\n      Editor: Editor\n    second:\n      enabled: 0\n      settings:\n        DefaultValueInitialized: true\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n') % guid
for f in sorted(os.listdir(A + '/Plugins')):
    if not f.endswith('.dll'): continue
    n = f[:-4]; g = get(rd(A + '/Plugins/' + f + '.meta'), 'guid'); os.remove(A + '/Plugins/' + f); os.remove(A + '/Plugins/' + f + '.meta')
    if n in RENAME or n in KEEP_DLL:
        m = RENAME.get(n, n); shutil.copy(DLLS + '/' + m + '.dll', A + '/Plugins/'); wr(A + '/Plugins/' + m + '.dll.meta', dll_meta(g)); cnt['assemblies'] += 1
    else: notes['assembly left out: ' + n] += 1
# the two small run-time libraries of Unity's old UnityScript language, which came with the game; Unity 2022 has none
for n in ('Boo.Lang', 'UnityScript.Lang'):
    shutil.copy(DLLS + '/' + n + '.dll', A + '/Plugins/'); wr(A + '/Plugins/' + n + '.dll.meta', dll_meta(guid_for('Plugins/' + n))); KEEP_DLL.add(n); cnt['assemblies'] += 1
# IL2CPP must not strip what only scene files mention
wr(A + '/link.xml', '<linker>\n' + ''.join('  <assembly fullname="%s" preserve="all"/>\n' % n for n in list(RENAME.values()) + sorted(KEEP_DLL) + ['JazzShim']) + '  <assembly fullname="UnityEngine.ParticleSystemModule" preserve="all"/>\n</linker>\n')

# ---- the port's own files; metas get fixed ids so scenes can name the scripts ----
for r, _, fs in os.walk(PORT + '/Assets'):
    for f in fs:
        if f.endswith('.meta'): continue
        rel = os.path.relpath(os.path.join(r, f), PORT + '/Assets'); os.makedirs(os.path.dirname(A + '/' + rel), exist_ok=True); shutil.copy(os.path.join(r, f), A + '/' + rel)
        if f.endswith('.cs'): wr(A + '/' + rel + '.meta', script_meta(guid_for(rel)))
        elif f.endswith(('.shader', '.cginc')): wr(A + '/' + rel + '.meta', 'fileFormatVersion: 2\nguid: %s\nShaderImporter:\n  externalObjects: {}\n  defaultTextures: []\n  nonModifiableTextures: []\n  userData:\n' % guid_for(rel))
        elif f.endswith('.mm'): wr(A + '/' + rel + '.meta', 'fileFormatVersion: 2\nguid: %s\nPluginImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  iconMap: {}\n  executionOrder: {}\n  isPreloaded: 0\n  platformData:\n  - first:\n      Any:\n    second:\n      enabled: 0\n      settings: {}\n  - first:\n      iPhone: iOS\n    second:\n      enabled: 1\n      settings:\n        AddToEmbeddedBinaries: false\n        CompileFlags: -fobjc-arc\n        FrameworkDependencies: GameController;CoreHaptics;AVFoundation;\n  userData:\n' % guid_for(rel))
shutil.rmtree(A + '/Editor/AssetRipperPatches', ignore_errors=True)
shim = lambda n: '{fileID: 11500000, guid: %s, type: 3}' % guid_for('JazzPort/Runtime/%s.cs' % n)

# ---- flat pictures and animation controllers, in the 2022 layout ----
def sprite(t):
    v = re.findall(r'pos: \{x: (\S+), y: (\S+), z: (\S+)\}', t); ix = re.search(r'^    indices: (\w+)', t, re.M)[1]; n = len(v)
    assert n and len(ix) % 12 == 0 and max(struct.unpack('<%dH' % (len(ix) // 4), bytes.fromhex(ix))) < n
    data = b''.join(struct.pack('<3f', *map(float, q)) for q in v); rect = lambda k, i: re.search(r'^%s%s:\n((?:%s  .*\n)+)' % (i, k, i), t, re.M)[0]
    w, h = [float(re.search(r'^    %s: (\S+)' % k, rect('m_Rect', '  '), re.M)[1]) for k in ('width', 'height')]; ox, oy = map(float, re.search(r'm_Offset: \{x: (\S+), y: (\S+)\}', t).groups())
    ch = '      - stream: 0\n        offset: 0\n        format: 0\n        dimension: %d\n'
    return ('%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!213 &21300000\nSprite:\n  m_ObjectHideFlags: 0\n' + NEWHEAD + '  m_Name: %s\n' % get(t, 'm_Name') + rect('m_Rect', '  ') + ''.join('  %s: %s\n' % (k, get(t, k)) for k in ('m_Offset', 'm_Border', 'm_PixelsToUnits')) +
        '  m_Pivot: {x: %.9g, y: %.9g}\n  m_Extrude: 1\n  m_IsPolygon: 0\n  m_AtlasName:\n  m_PackingTag:\n  m_RenderDataKey:\n    %s: 21300000\n  m_AtlasTags: []\n  m_SpriteAtlas: {fileID: 0}\n' % (.5 - ox / w, .5 - oy / h, hashlib.md5(get(t, 'm_Name').encode()).hexdigest()) +
        '  m_RD:\n    serializedVersion: 3\n    texture: %s\n    alphaTexture: {fileID: 0}\n    secondaryTextures: []\n    m_SubMeshes:\n    - serializedVersion: 2\n      firstByte: 0\n      indexCount: %d\n      topology: 0\n      baseVertex: 0\n      firstVertex: 0\n      vertexCount: %d\n      localAABB:\n        m_Center: {x: 0, y: 0, z: 0}\n        m_Extent: {x: 0, y: 0, z: 0}\n' % (re.search(r'^    texture: (.*)', t, re.M)[1], len(ix) // 4, n) +
        '    m_IndexBuffer: %s\n    m_VertexData:\n      serializedVersion: 3\n      m_VertexCount: %d\n      m_Channels:\n%s      m_DataSize: %d\n      _typelessdata: %s\n    m_Bindpose: []\n' % (ix, n, ch % 3 + (ch % 0) * 13, len(data), data.hex()) + rect('textureRect', '    ') +
        '    textureRectOffset: %s\n    atlasRectOffset: {x: -1, y: -1}\n    settingsRaw: 64\n    uvTransform: %s\n    downscaleMultiplier: 1\n  m_PhysicsShape: []\n  m_Bones: []\n  m_SpriteID:\n' % (re.search(r'^    textureRectOffset: (.*)', t, re.M)[1], re.search(r'^    uvTransform: (.*)', t, re.M)[1]))
def controller(t): # both of the game's have one state; one also restarts it from "any state"
    name = get(t, 'm_Name'); st = state_text[re.search(r'm_DefaultState: \{fileID: \d+, guid: (\w+)', t)[1]]; assert t.count('--- !u!1107 ') == 1 and t.count('--- !u!1101 ') <= 1 and 'm_AnimatorParameters: []' in t
    tr = re.search(r'--- !u!1101 &(\d+)\n(.*)', t, re.S); head = lambda c, i, n, v: '--- !u!%d &%s\n%s:\n' % (c, i, n) + ('  serializedVersion: %d\n' % v) + '  m_ObjectHideFlags: 1\n' + NEWHEAD; b = ''
    if tr:
        g = tr[2]; assert 'm_ConditionMode: 5' in g and g.count('m_ConditionMode') == 1
        b = (head(1101, tr[1], 'AnimatorStateTransition', 3) + '  m_Name:\n  m_Conditions: []\n  m_DstStateMachine: {fileID: 0}\n  m_DstState: {fileID: 110200000}\n  m_Solo: 0\n  m_Mute: 0\n  m_IsExit: 0\n  m_TransitionDuration: %s\n  m_TransitionOffset: %s\n  m_ExitTime: %s\n  m_HasExitTime: 1\n  m_HasFixedDuration: 0\n  m_InterruptionSource: 0\n  m_OrderedInterruption: 1\n  m_CanTransitionToSelf: %s\n'
             % (get(g, 'm_TransitionDuration'), get(g, 'm_TransitionOffset'), re.search(r'm_ExitTime: (\S+)', g)[1], get(g, 'm_CanTransitionToSelf')))
    return ('%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!91 &9100000\nAnimatorController:\n  m_ObjectHideFlags: 0\n' + NEWHEAD + '  m_Name: ' + name + '\n  serializedVersion: 5\n  m_AnimatorParameters: []\n  m_AnimatorLayers:\n  - serializedVersion: 5\n    m_Name: Base Layer\n    m_StateMachine: {fileID: 110747589}\n    m_Mask: {fileID: 0}\n    m_Motions: []\n    m_Behaviours: []\n    m_BlendingMode: 0\n    m_SyncedLayerIndex: -1\n    m_DefaultWeight: 0\n    m_IKPass: 0\n    m_SyncedLayerAffectsTiming: 0\n    m_Controller: {fileID: 9100000}\n' +
        head(1107, '110747589', 'AnimatorStateMachine', 6) + '  m_Name: Base Layer\n  m_ChildStates:\n  - serializedVersion: 1\n    m_State: {fileID: 110200000}\n    m_Position: {x: 300, y: 0, z: 0}\n  m_ChildStateMachines: []\n  m_AnyStateTransitions:%s\n  m_EntryTransitions: []\n  m_StateMachineTransitions: {}\n  m_StateMachineBehaviours: []\n  m_AnyStatePosition: {x: 50, y: 20, z: 0}\n  m_EntryPosition: {x: 50, y: 120, z: 0}\n  m_ExitPosition: {x: 800, y: 120, z: 0}\n  m_ParentStateMachinePosition: {x: 800, y: 20, z: 0}\n  m_DefaultState: {fileID: 110200000}\n' % ('\n  - {fileID: %s}' % tr[1] if tr else ' []') +
        head(1102, '110200000', 'AnimatorState', 6) + '  m_Name: %s\n  m_Speed: %s\n  m_CycleOffset: %s\n  m_Transitions: []\n  m_StateMachineBehaviours: []\n  m_Position: {x: 50, y: 50, z: 0}\n  m_IKOnFeet: %s\n  m_WriteDefaultValues: 1\n  m_Mirror: %s\n  m_SpeedParameterActive: 0\n  m_MirrorParameterActive: 0\n  m_CycleOffsetParameterActive: 0\n  m_TimeParameterActive: 0\n  m_Motion: %s\n  m_Tag:\n  m_SpeedParameter:\n  m_MirrorParameter:\n  m_CycleOffsetParameter:\n  m_TimeParameter:\n'
            % (get(st, 'm_Name'), get(st, 'm_Speed'), get(st, 'm_CycleOffset'), get(st, 'm_IKOnFeet'), get(st, 'm_Mirror'), re.search(r'm_Motions:\n  - (.*)', st)[1]) + b)
state_text = {g: rd(p) for g, p in path_of.items() if p.endswith('.state')}
for g, p in path_of.items():
    if p.endswith('.state'): os.remove(p); os.remove(p + '.meta') # now inside its controller

# ---- movies: the clip becomes a RenderTexture under the same id, the picture is an mp4 ----
def rt_asset(name, w, h, depth=0, aa=1, filt=1, wrap=1):
    return ('%%YAML 1.1\n%%TAG !u! tag:unity3d.com,2011:\n--- !u!84 &8400000\nRenderTexture:\n  m_ObjectHideFlags: 0\n%s  m_Name: %s\n  m_ImageContentsHash:\n    serializedVersion: 2\n    Hash: 00000000000000000000000000000000\n  m_IsAlphaChannelOptional: 0\n  serializedVersion: 5\n  m_Width: %d\n  m_Height: %d\n  m_AntiAliasing: %d\n  m_MipCount: -1\n'
        '  m_DepthStencilFormat: %d\n  m_ColorFormat: 8\n  m_MipMap: 0\n  m_GenerateMips: 1\n  m_SRGB: 0\n  m_UseDynamicScale: 0\n  m_BindMS: 0\n  m_EnableCompatibleFormat: 1\n  m_EnableRandomWrite: 0\n  m_TextureSettings:\n    serializedVersion: 2\n    m_FilterMode: %d\n    m_Aniso: 0\n    m_MipBias: 0\n    m_WrapU: %d\n    m_WrapV: %d\n    m_WrapW: %d\n  m_Dimension: 2\n  m_VolumeDepth: 1\n  m_ShadowSamplingMode: 2\n') % (NEWHEAD, name, w, h, aa, {0: 0, 1: 90, 2: 92}[depth], filt, wrap, wrap, wrap)
nat_meta = lambda g, i: 'fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: %s\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n' % (g, i)
movie = set(); os.makedirs(A + '/StreamingAssets', exist_ok=True); shutil.rmtree(A + '/StreamingAssets'); os.makedirs(A + '/StreamingAssets/JazzMovies') # the old contents were PlayStation files
if os.path.exists(A + '/StreamingAssets.meta'): os.remove(A + '/StreamingAssets.meta')
for g, p in list(path_of.items()):
    if kind[g] != '.ogv': continue
    n = os.path.basename(p)[:-4]; w, h = json.loads(subprocess.run(['ffprobe', '-v', 'error', '-select_streams', 'v:0', '-show_entries', 'stream=width,height', '-of', 'json', p], capture_output=True, check=True).stdout)['streams'][0].values()
    os.remove(p); os.remove(p + '.meta'); q = p[:-4] + '.renderTexture'; wr(q, rt_asset(n, w, h)); wr(q + '.meta', nat_meta(g, 8400000)); movie.add(g); path_of[g] = q; kind[g] = '.renderTexture'
    if not os.path.exists(A + '/StreamingAssets/JazzMovies/' + n + '.mp4'): shutil.copy(MOV + '/' + n + '.mp4', A + '/StreamingAssets/JazzMovies/'); cnt['movies'] += 1
# one sound of the game is the sound track inside a movie. AssetRipper leaves it out, and its numbers are new in every export, so the one sound that is asked for but missing is it
lost = set()
for r, _, fs in os.walk(A):
    for f in fs:
        if f.endswith(('.unity', '.prefab')): lost |= {g for g in re.findall(r'\{fileID: 8300000, guid: (\w{32})', rd(os.path.join(r, f))) if g not in path_of}
if len(lost) != 1: sys.exit('expected exactly one sound without a file (the movie sound track), found %d: is this export complete?' % len(lost))
ogv = os.path.join(SRC, 'Assets/Resources/videos/dancerJungle.ogv'); snd = 'AudioClip/dancerJungle320 audio.ogg'
subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', ogv, '-vn', '-c:a', 'copy', A + '/' + snd], check=True)
wr(A + '/' + snd + '.meta', 'fileFormatVersion: 2\nguid: %s\nAudioImporter:\n  3D: 1\n' % lost.pop())
wr(A + '/Resources/jazz_movies.txt', rd(MOV + '/jazz_movies.txt')); wr(A + '/Resources/jazz_clips2d.txt', '\n'.join(sorted(n2 - n3)) + '\n')

# ---- controls table ----
ax = rd(SRC + '/ProjectSettings/InputManager.asset').split('  - serializedVersion: 3\n')[1:]
unq = lambda s: s[1:-1] if s[:1] in '\'"' and len(s) > 1 else s
wr(A + '/Resources/jazz_axes.txt', ''.join('\t'.join(unq(get(b, k, '')) for k in ('m_Name', 'positiveButton', 'negativeButton', 'altPositiveButton', 'altNegativeButton', 'gravity', 'dead', 'sensitivity', 'snap', 'invert', 'type', 'axis', 'joyNum')) + '\n' for b in ax)); cnt['input axes'] = len(ax)

# ---- shaders: new ones by name, everything else keeps a stub so nothing is pink without a log line ----
new_shader = {}
for r, _, fs in os.walk(PORT + '/Assets/JazzPort/Shaders'):
    for f in fs:
        if f.endswith('.shader'): new_shader[re.search(r'Shader\s+"([^"]+)"', rd(os.path.join(r, f)))[1]] = 'JazzPort/Shaders/' + os.path.relpath(os.path.join(r, f), PORT + '/Assets/JazzPort/Shaders')
shader_ref = {}; have_old = {}; text_of = {}
def unyaml(t): # the text of a shader that was saved as an asset
    m = re.search(r'm_Script: "((?:[^"\\]|\\.|\n)*)"', t); x = re.sub(r'\n\s*', '', m[1])
    return re.sub(r'\\(x[0-9a-fA-F]{2}|.)', lambda k: {'n': '\n', 't': '\t', '"': '"', '\\': '\\', 'r': ''}.get(k[1], k[1]), x, flags=re.S)
for g, p in list(path_of.items()):
    if kind[g] not in ('.shader', '.asset'): continue
    t = rd(p)
    if kind[g] == '.asset' and '--- !u!48 ' not in t[:200]: continue
    t = unyaml(t) if kind[g] == '.asset' else t; name = re.search(r'Shader\s+"([^"]+)"', t)[1]
    have_old.setdefault(name, []).append(g); text_of.setdefault(name, t); os.remove(p); os.remove(p + '.meta')
refs = collections.Counter()
for r, _, fs in os.walk(A):
    for f in fs:
        if f.endswith(('.mat', '.unity', '.prefab', '.asset')) and '/Mesh/' not in r + '/': refs.update(g for g in re.findall(r'\{fileID: 4800000, guid: (\w+)', rd(os.path.join(r, f))))
# asked for by name from scripts that are in use
BY_NAME = ['CameraFilterPack/Real_VHS', 'Shader Forge/SFRLineBackground', 'Shader Forge/SFRLineColorBlended', 'Unlit']
missing = collections.Counter(); unneeded = 0; found = []
# a shader may borrow passes from another one
need = [n for n, gs in have_old.items() if n in BY_NAME or sum(refs[g] for g in gs)]; borrowed = set()
while need:
    for u in re.findall(r'^\s*UsePass\s+"([^"]+)/[^/"]+"', text_of[need.pop()], re.M):
        if u in have_old and u not in borrowed: borrowed.add(u); need.append(u)
for name, gs in sorted(have_old.items()):
    n = sum(refs[g] for g in gs); rel = new_shader.get(name)
    if not rel and (n or name in BY_NAME or name in borrowed):
        try:
            txt = translate_shaders.translate(text_of[name], []); rel = 'JazzPort/Translated/' + re.sub(r'[^\w.()~ -]+', '_', name) + '.shader'
            txt = re.sub(r'\{\s*TexGen \w+\s*\}', '{}', txt); wr(A + '/' + rel, txt); wr(A + '/' + rel + '.meta', 'fileFormatVersion: 2\nguid: %s\nShaderImporter:\n  externalObjects: {}\n  defaultTextures: []\n  nonModifiableTextures: []\n  userData:\n' % guid_for(rel)); cnt['shaders translated'] += 1
        except translate_shaders.No as x: missing['%s (%s)' % (name, x)] += n; rel = 'JazzPort/Shaders/Missing.shader'
    elif rel: cnt['shaders written for the port'] += 1
    else: unneeded += 1; continue
    if name in BY_NAME: found.append(guid_for(rel))
    for g in gs: shader_ref[g] = guid_for(rel)
notes['shaders of the game that nothing in use refers to (left out)'] = unneeded
BUILTIN = {'7': 'Diffuse'} # 10101 GUI/Text Shader is the same in 2022

# ---- scene and prefab blocks ----
BOX = re.compile(r'^--- !u!(\d+) &(-?\d+)(.*)\n', re.M)
rgba = lambda v: (lambda n: '{r: %.7g, g: %.7g, b: %.7g, a: %.7g}' % tuple((n >> s & 255) / 255 for s in (0, 8, 16, 24)))(int(v))
def mono(go, name, en, fields): return 'MonoBehaviour:\n  m_ObjectHideFlags: 0\n' + NEWHEAD + '  m_GameObject: %s\n  m_Enabled: %s\n  m_EditorHideFlags: 0\n  m_Script: %s\n  m_Name: \n  m_EditorClassIdentifier: \n%s' % (go, en, shim(name), fields)
def emitter(b, an, pr):
    f = '  m_Emit: %s\n  s:\n' % get(b, 'm_Emit')
    for k in ('minSize', 'maxSize', 'minEnergy', 'maxEnergy', 'minEmission', 'maxEmission', 'worldVelocity', 'localVelocity', 'rndVelocity', 'tangentVelocity', 'emitterVelocityScale', 'angularVelocity', 'rndAngularVelocity', 'rndRotation'): f += '    %s: %s\n' % (k, get(b, k))
    f += '    worldSpace: %s\n    oneShot: %s\n    ellipsoid: %s\n    minEmitterRange: %s\n    hasAnimator: %d\n' % (get(b, 'Simulate in Worldspace?'), get(b, 'm_OneShot'), get(b, 'm_Ellipsoid'), get(b, 'm_MinEmitterRange'), an is not None)
    if an:
        f += '    animateColor: %s\n' % get(an, 'Does Animate Color?')
        for i, c in enumerate(re.findall(r'rgba: (\d+)', an)): f += '    c%d: %s\n' % (i, rgba(c))
        for k in ('worldRotationAxis', 'localRotationAxis', 'rndForce', 'force', 'sizeGrow', 'damping', 'autodestruct'): f += '    %s: %s\n' % (k, get(an, k))
    f += '  rendererEnabled: %d\n' % (pr is not None and get(pr, 'm_Enabled') == '1')
    if pr:
        mats = re.search(r'  m_Materials:(.*)\n((?:  - .*\n)*)', pr); f += '  materials:' + (mats[1] + '\n' + mats[2] if mats[2] else ' []\n')
        for k, o in (('stretchParticles', 'm_StretchParticles'), ('lengthScale', 'm_LengthScale'), ('velocityScale', 'm_VelocityScale'), ('cameraVelocityScale', 'm_CameraVelocityScale'), ('maxParticleSize', 'm_MaxParticleSize'), ('uvTileX', 'x Tile'), ('uvTileY', 'y Tile'), ('uvCycles', 'cycles'), ('sortingOrder', 'm_SortingOrder')): f += '  %s: %s\n' % (k, get(pr, o))
    return mono(get(b, 'm_GameObject'), 'ParticleEmitter', get(b, 'm_Enabled', '1'), f)
def light(b):
    lm = get(b, 'm_Lightmapping'); dead = lm == '2' and get(b, 'm_ActuallyLightmapped') == '1' # baked only: never shone in the game itself
    sh = b[b.index('  m_Shadows:'):]; kind_ = get(b, 'm_Type'); en = get(b, 'm_Enabled')
    if kind_ == '3' or dead: en = '0'; cnt['lights that exist only in the lightmaps'] += 1
    return ('Light:\n  m_ObjectHideFlags: 0\n' + NEWHEAD + '  m_GameObject: %s\n  m_Enabled: %s\n  serializedVersion: 10\n  m_Type: %s\n  m_Shape: 0\n  m_Color: %s\n  m_Intensity: %.9g\n  m_Range: %s\n  m_SpotAngle: %s\n  m_InnerSpotAngle: 0\n  m_CookieSize: %s\n'
        '  m_Shadows:\n    m_Type: %s\n    m_Resolution: %s\n    m_CustomResolution: -1\n    m_Strength: %s\n    m_Bias: %s\n    m_NormalBias: 0\n    m_NearPlane: 0.2\n  m_Cookie: %s\n  m_DrawHalo: %s\n  m_Flare: %s\n  m_RenderMode: %s\n  m_CullingMask:\n    serializedVersion: 2\n    m_Bits: %s\n'
        '  m_RenderingLayerMask: 1\n  m_Lightmapping: 4\n  m_LightShadowCasterMode: 0\n  m_AreaSize: {x: 1, y: 1}\n  m_BounceIntensity: 1\n  m_ColorTemperature: 6570\n  m_UseColorTemperature: 0\n  m_UseBoundingSphereOverride: 0\n  m_UseViewFrustumForShadowCasterCull: 1\n  m_ShadowRadius: 0\n  m_ShadowAngle: 0\n') % (
        get(b, 'm_GameObject'), en, kind_, get(b, 'm_Color'), 2 * float(get(b, 'm_Intensity')), get(b, 'm_Range'), get(b, 'm_SpotAngle'), get(b, 'm_CookieSize'), get(sh, 'm_Type'), get(sh, 'm_Resolution'), get(sh, 'm_Strength'), get(sh, 'm_Bias'), get(b, 'm_Cookie', '{fileID: 0}'), get(b, 'm_DrawHalo'), get(b, 'm_Flare', '{fileID: 0}'), get(b, 'm_RenderMode'), get(b, 'm_Bits'))
def rendersettings(b):
    amb = get(b, 'm_AmbientLight'); keep = ''.join('  %s: %s\n' % (k, get(b, k, '{fileID: 0}')) for k in ('m_Fog', 'm_FogColor', 'm_FogMode', 'm_FogDensity', 'm_LinearFogStart', 'm_LinearFogEnd'))
    return 'RenderSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 9\n' + keep + '  m_AmbientSkyColor: %s\n  m_AmbientEquatorColor: %s\n  m_AmbientGroundColor: %s\n  m_AmbientIntensity: 1\n  m_AmbientMode: 3\n  m_SubtractiveShadowColor: {r: 0, g: 0, b: 0, a: 1}\n' % (amb, amb, amb) + ''.join('  %s: %s\n' % (k, get(b, k, '{fileID: 0}')) for k in ('m_SkyboxMaterial', 'm_HaloStrength', 'm_FlareStrength', 'm_FlareFadeSpeed', 'm_HaloTexture', 'm_SpotCookie')) + '  m_DefaultReflectionMode: 1\n  m_DefaultReflectionResolution: 128\n  m_ReflectionBounces: 1\n  m_ReflectionIntensity: 0\n  m_CustomReflection: {fileID: 0}\n  m_Sun: {fileID: 0}\n  m_UseRadianceAmbientProbe: 0\n'
LMSET = 'LightmapSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 12\n  m_GIWorkflowMode: 1\n  m_GISettings:\n    serializedVersion: 2\n    m_BounceScale: 1\n    m_IndirectOutputScale: 1\n    m_AlbedoBoost: 1\n    m_EnvironmentLightingMode: 0\n    m_EnableBakedLightmaps: 0\n    m_EnableRealtimeLightmaps: 0\n  m_LightingDataAsset: {fileID: 0}\n  m_LightingSettings: {fileID: 0}\n'
NAVSET = 'NavMeshSettings:\n  serializedVersion: 2\n  m_ObjectHideFlags: 0\n  m_BuildSettings:\n    serializedVersion: 3\n    agentTypeID: 0\n    agentRadius: 0.5\n    agentHeight: 2\n    agentSlope: 45\n    agentClimb: 0.4\n  m_NavMeshData: {fileID: 0}\n'
OCC = 'OcclusionCullingSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 2\n  m_OcclusionBakeSettings:\n    smallestOccluder: 5\n    smallestHole: 0.25\n    backfaceThreshold: 100\n  m_SceneGUID: 00000000000000000000000000000000\n  m_OcclusionCullingData: {fileID: 0}\n'
REF = re.compile(r'\{fileID: (-?\d+), guid: (\w{32}), type: \d\}')
def fixref(m):
    f, g = m[1], m[2]
    if g in movie: return '{fileID: 8400000, guid: %s, type: 2}' % g
    if g in shader_ref: return '{fileID: 4800000, guid: %s, type: 3}' % shader_ref[g]
    k = kind.get(g)
    if k == '.prefab': return '{fileID: %s, guid: %s, type: 3}' % (f, g)
    return m[0]
curve0 = lambda b: re.sub(r'(  panLevelCustomCurve:\n(?:   .*\n)*?    m_Curve:\n)(?:    [- ] ?.*\n)*?(    m_PreInfinity)', r'\1    - time: 0\n      value: 0\n      inSlope: 0\n      outSlope: 0\n      tangentMode: 0\n\2', b, count=1)

def untwin(t):
    # AssetRipper once in a while gives two objects of a file the same id. The second one gets a new id; which of the two a reference means follows from the hierarchy.
    parts = BOX.split(t); L = [[int(parts[i]), int(parts[i + 1]), parts[i + 2], parts[i + 3]] for i in range(1, len(parts), 4)]; ids = collections.Counter(b[1] for b in L); two = {i for i, n in ids.items() if n > 1}
    if not two: return t
    assert max(ids[i] for i in two) == 2; seen = set(); used = set(ids); at = {}
    for b in L: at.setdefault(b[1], b)
    one = lambda i: at[i] if ids[i] == 1 else (_ for _ in ()).throw(AssertionError('%d is a twin too' % i))
    def swap(b, what, old, new): x = b[3].replace(what % old, what % new); assert x != b[3] and b[3].count(what % old) == 1; b[3] = x
    for b in L:
        c, i, _, x = b
        if i not in two or i not in seen: seen.add(i); continue
        n = i + 1
        while n in used: n += 1
        used.add(n); b[1] = n; cnt['objects that shared an id'] += 1
        if c == 1:
            for k in re.findall(r'^  - \d+: \{fileID: (\d+)\}', x, re.M): swap(one(int(k)), '  m_GameObject: {fileID: %d}', i, n)
        else:
            swap(one(int(re.search(r'm_GameObject: \{fileID: (\d+)', x)[1])), ': {fileID: %d}', i, n)
            if c == 4:
                f = int(re.search(r'm_Father: \{fileID: (\d+)', x)[1])
                if f: swap(one(f), '  - {fileID: %d}', i, n)
                for k in re.findall(r'^  - \{fileID: (\d+)\}', x, re.M): swap(one(int(k)), '  m_Father: {fileID: %d}', i, n)
    return parts[0] + ''.join('--- !u!%d &%d%s\n%s' % tuple(b) for b in L)
def scene(p, expect):
    t = untwin(rd(p)); head = t[:t.index('--- !u!')]; parts = BOX.split(t[len(head):])[1:]; is_scene = p.endswith('.unity'); name = os.path.relpath(p, A)
    B = collections.OrderedDict((int(parts[i + 1]), [int(parts[i]), parts[i + 2], parts[i + 3]]) for i in range(0, len(parts), 4)); assert len(B) == len(parts) // 4, p; byGO = collections.defaultdict(dict); ident = {}
    for i, (c, _, b) in B.items():
        if c != 1 and '  m_GameObject: {fileID: ' in b: byGO[int(re.search(r'm_GameObject: \{fileID: (-?\d+)', b)[1])].setdefault(c, i)
    drop = set(); as114 = set(); e = collections.Counter()
    kids = {}; parent = {}
    for i, (c, _, b) in B.items():
        if c == 4: go = int(re.search(r'm_GameObject: \{fileID: (-?\d+)', b)[1]); kids[i] = go; parent[i] = int(re.search(r'm_Father: \{fileID: (-?\d+)', b)[1])
    tr = {g: i for i, g in kids.items()}
    def moving(go): # is there a non-kinematic body on this object or above it?
        i = tr.get(go)
        while i:
            rb = byGO[kids[i]].get(54)
            if rb: return get(B[rb][2], 'm_IsKinematic') == '0'
            i = parent.get(i)
        return False
    rnd, lights, off = [], [], 0
    for i, v in B.items():
        c, _, b = v; e[c] += 1
        if c in (92, 127, 1001): drop.add(i); continue
        if c == 15:
            go = byGO[int(re.search(r'fileID: (-?\d+)', get(b, 'm_GameObject'))[1])]; an, pr = go.get(12), go.get(26); v[2] = emitter(b, B[an][2] if an else None, B[pr][2] if pr else None); v[0] = 114; as114.add(i); cnt['old particle emitters'] += 1; continue
        if c in (12, 26): drop.add(i); cnt['old particle parts merged'] += 1; continue
        if c == 131: v[0] = 114; as114.add(i); v[2] = mono(get(b, 'm_GameObject'), 'GUITexture', get(b, 'm_Enabled'), b[b.index('  m_Texture:'):]); cnt['GUITexture'] += 1; continue
        if c == 132: v[0] = 114; as114.add(i); v[2] = mono(get(b, 'm_GameObject'), 'GUIText', get(b, 'm_Enabled'), b[b.index('  m_Text:'):]); cnt['GUIText'] += 1; continue
        if c == 108:
            v[2] = light(b); cnt['lights'] += 1
            if get(b, 'm_ActuallyLightmapped') == '1' and get(b, 'm_Lightmapping') != '2': lights.append(i)
            continue
        if c == 104: v[2] = rendersettings(b); continue
        if c == 157:
            maps = [((re.search(r'm_Lightmap: (.*)', x))[1], (re.search(r'm_IndirectLightmap: (.*)', x) or [0, '{fileID: 0}'])[1]) for x in re.findall(r'  - (?:serializedVersion.*\n    )?m_Lightmap: .*\n(?:    .*\n)*', b)]; v[2] = LMSET
            if get(b, 'm_LightProbes', '{fileID: 0}') != '{fileID: 0}': notes['scene with light probes (not carried over): ' + name] += 1
            continue
        if c == 196: nav = get(b, 'm_NavMesh', '{fileID: 0}'); v[2] = NAVSET; q = path_of.get((re.search(r'guid: (\w+)', nav) or [0, ''])[1]); expect['navmesh'] = os.path.basename(q)[:-6] if q else None; continue
        if c == 29 and is_scene: v[2] = OCC; continue
        x = re.search(r'^  m_LightmapIndex: (\d+)', b, re.M)
        if x and int(x[1]) < 254:
            so = get(b, 'm_LightmapTilingOffset')
            if is_scene: rnd.append((i, int(x[1]), so))
            else: notes['prefab part with its own lightmap index (ignored, as nothing is baked for it)'] += 1
        if c == 64:
            b = b.replace('  m_SmoothSphereCollisions: 0\n', '').replace('  m_SmoothSphereCollisions: 1\n', '')
            if get(b, 'm_Convex') == '0' and get(b, 'm_IsTrigger') == '1': # hollow meshes cannot be triggers any more
                if 'm_Name: highwaySegCollision' in B[int(re.search(r'fileID: (-?\d+)', get(b, 'm_GameObject'))[1])][2]: b = sub1(b, 'm_Enabled', '0'); cnt['unused road triggers switched off'] += 1 # no script, no tag: nothing reads them, and a convex one would fill the road's curves
                else: b = sub1(b, 'm_Convex', '1'); cnt['hollow triggers made convex'] += 1
            if get(b, 'm_Convex') == '0' and moving(int(re.search(r'fileID: (-?\d+)', get(b, 'm_GameObject'))[1])): b = sub1(b, 'm_Convex', '1'); cnt['concave colliders on moving bodies made convex'] += 1
            if 'm_CookingOptions' not in b: b = b.replace('  m_Mesh: ', '  m_CookingOptions: 30\n  m_Mesh: ')
        if c == 82:
            g = re.search(r'm_audioClip: \{fileID: \d+, guid: (\w+)', b)
            if g and g[1] in clip2d:
                if not re.search(r'panLevelCustomCurve:\n    serializedVersion: 2\n    m_Curve:\n    - time: 0\n      value: 1\n', b): notes['2D sound on a source with its own pan level'] += 1
                b = curve0(b); cnt['sound sources set to 2D'] += 1
        v[2] = b
    out = [head.replace('\r', '')]
    if is_scene and rnd and maps:
        # one extra object that puts the lightmaps back when the scene starts
        top = max(B) + 1; ids = (top, top + 1, top + 2)
        f = '  maps:\n' + ''.join('  - %s\n' % REF.sub(fixref, a) for a, _ in maps)
        f += '  renderers:\n' + ''.join('  - {fileID: %d}\n' % r for r, _, _ in rnd) + '  index:%s\n' % (' ' + ''.join(struct.pack('<i', k).hex() for _, k, _ in rnd)) + '  scaleOffset:\n' + ''.join('  - %s\n' % s for _, _, s in rnd)
        f += '  bakedLights:' + ('\n' + ''.join('  - {fileID: %d}\n' % l for l in lights) if lights else ' []\n')
        B[ids[0]] = [1, '', 'GameObject:\n  m_ObjectHideFlags: 0\n  serializedVersion: 6\n  m_Component:\n  - component: {fileID: %d}\n  - component: {fileID: %d}\n  m_Layer: 0\n  m_Name: JazzLightmaps\n  m_TagString: Untagged\n  m_Icon: {fileID: 0}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: 1\n' % ids[1:]]
        B[ids[1]] = [4, '', 'Transform:\n  m_ObjectHideFlags: 0\n  m_GameObject: {fileID: %d}\n  serializedVersion: 2\n  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_Children: []\n  m_Father: {fileID: 0}\n' % ids[0]]
        B[ids[2]] = [114, '', mono('{fileID: %d}' % ids[0], 'JazzLightmaps', '1', f)]; cnt['scenes with lightmaps'] += 1; cnt['renderers with lightmaps'] += len(rnd); cnt['lights already in the lightmaps'] += len(lights)
        bad = [k for _, k, _ in rnd if k >= len(maps)]; notes['renderer with a lightmap number that does not exist'] += len(bad)
    for i, (c, rest, b) in B.items():
        if i in drop: continue
        if c == 1:
            b = re.sub(r'^  - \d+: \{fileID: (-?\d+)\}\n', lambda m: '' if int(m[1]) in drop else '  - component: {fileID: %s}\n' % m[1], b, flags=re.M).replace('  serializedVersion: 4\n', '  serializedVersion: 6\n', 1)
        b = re.sub(r'^  m_PrefabParentObject: .*\n', NEWHEAD, b, count=1, flags=re.M); b = re.sub(r'^  m_PrefabInternal: .*\n', '', b, count=1, flags=re.M)
        if not is_scene: b = re.sub(r'^  m_ObjectHideFlags: \d+', '  m_ObjectHideFlags: 0', b, count=1, flags=re.M)
        out.append('--- !u!%d &%d%s\n' % (c, i, rest)); out.append(REF.sub(fixref, b))
        ident[i] = c
    if is_scene: # the order Unity 4 kept its top level objects in is by id
        roots = [i for i, (c, _, b) in B.items() if c == 4 and i not in drop and re.search(r'm_Father: \{fileID: 0\}', b)]
        out.append('--- !u!1660057539 &9223372036854775807\nSceneRoots:\n  m_ObjectHideFlags: 0\n  m_Roots:\n' + ''.join('  - {fileID: %d}\n' % r for r in roots))
    txt = ''.join(out)
    for r in set(re.findall(r'\{fileID: (-?\d+)\}', txt)) - {'0'}:
        if int(r) not in ident and int(r) in drop: notes['reference to a dropped part'] += txt.count('{fileID: %s}' % r)
        elif int(r) not in ident: notes['reference to nothing in %s' % name] += 1
    wr(p, txt); expect['classes'] = dict(sorted((str(k), n) for k, n in collections.Counter(c for i, (c, _, _) in B.items() if i not in drop).items()))
    return B

# ---- everything else ----
def material(t):
    m = re.search(r'm_Shader: \{fileID: (-?\d+), guid: (0{16}\w+)', t)
    if m and m[1] in BUILTIN and BUILTIN[m[1]] in new_shader: t = re.sub(r'm_Shader: \{.*\}', 'm_Shader: {fileID: 4800000, guid: %s, type: 3}' % guid_for(new_shader[BUILTIN[m[1]]]), t, count=1)
    sp = t.index('  m_SavedProperties:'); h, b = t[:sp], t[sp:]; o = '  m_SavedProperties:\n    serializedVersion: 3\n'
    for sec in ('m_TexEnvs', 'm_Floats', 'm_Colors'):
        x = re.search(r'^    %s:(.*)\n((?:      .*\n?)*)' % sec, b, re.M); o += '    %s:' % sec
        items = re.split(r'^      data:\n', x[2], flags=re.M)[1:]; o += '\n' if items else ' []\n'
        for it in items:
            k = get(it, 'name')
            if sec == 'm_TexEnvs': o += '    - %s:\n        m_Texture: %s\n        m_Scale: %s\n        m_Offset: %s\n' % (k, get(it, 'm_Texture'), get(it, 'm_Scale'), get(it, 'm_Offset'))
            else: o += '    - %s: %s\n' % (k, re.search(r'^        second: (.*)$', it, re.M)[1])
    kw = re.search(r'^  m_ShaderKeywords:(.*(?:\n  - .*)*)\n', h, re.M); h = h.replace(kw[0], '  m_ValidKeywords:%s\n  m_InvalidKeywords: []\n  m_LightmapFlags: 5\n  m_EnableInstancingVariants: 0\n  m_DoubleSidedGI: 0\n' % kw[1])
    return h.replace('  serializedVersion: 3\n', '  serializedVersion: 8\n', 1) + o + '  m_BuildTextureStacks: []\n'
def anim(t):
    ty = get(t, 'm_AnimationType'); return re.sub(r'^  m_AnimationType: .*$', '  m_Legacy: %d' % (ty == '1'), t, flags=re.M).replace('  serializedVersion: 4\n', '  serializedVersion: 6\n', 1)
def texture_meta(p, t):
    # sizes and formats: the picture files are already what the game had, the phone gets ASTC
    ty = get(t, 'textureType'); mode = get(t, 'spriteMode'); nrm = ty == '1'; cube = get(t, 'generateCubemap') != '0'; fmt = {'1': 48, '3': 50}.get(get(t, 'textureFormat'), 50) # ASTC 4x4 / 6x6
    if get(t, 'filterMode') == '0' or nrm: fmt = 48
    ps = ''.join('  - serializedVersion: 3\n    buildTarget: %s\n    maxTextureSize: %s\n    resizeAlgorithm: 0\n    textureFormat: %d\n    textureCompression: 1\n    compressionQuality: 50\n    crunchedCompression: 0\n    allowsAlphaSplitting: 0\n    overridden: %d\n' % (n, get(t, 'maxTextureSize'), f, o) for n, f, o in (('DefaultTexturePlatform', -1, 0), ('iPhone', fmt, 1)))
    w = get(t, 'wrapMode'); g = get(t, 'guid')
    return ('fileFormatVersion: 2\nguid: %s\nTextureImporter:\n  internalIDToNameTable: []\n  externalObjects: {}\n  serializedVersion: 12\n  mipmaps:\n    mipMapMode: 0\n    enableMipMap: %s\n    sRGBTexture: %d\n    linearTexture: 0\n    fadeOut: 0\n    borderMipMap: 0\n    mipMapsPreserveCoverage: 0\n    alphaTestReferenceValue: 0.5\n    mipMapFadeDistanceStart: 1\n    mipMapFadeDistanceEnd: 3\n'
        '  bumpmap:\n    convertToNormalMap: 0\n    externalNormalMap: 0\n    heightScale: 0.25\n    normalMapFilter: 0\n    flipGreenChannel: 0\n  isReadable: %s\n  streamingMipmaps: 0\n  vTOnly: 0\n  ignoreMipmapLimit: 0\n  grayScaleToAlpha: 0\n  generateCubemap: %s\n  cubemapConvolution: 0\n  seamlessCubemap: %d\n  textureFormat: 1\n  maxTextureSize: %s\n'
        '  textureSettings:\n    serializedVersion: 2\n    filterMode: %s\n    aniso: %s\n    mipBias: 0\n    wrapU: %s\n    wrapV: %s\n    wrapW: %s\n  nPOTScale: %s\n  lightmap: 0\n  compressionQuality: 50\n  spriteMode: %s\n  spriteExtrude: 1\n  spriteMeshType: 1\n  alignment: 0\n  spritePivot: {x: 0.5, y: 0.5}\n  spritePixelsToUnits: %s\n  spriteBorder: {x: 0, y: 0, z: 0, w: 0}\n  spriteGenerateFallbackPhysicsShape: 0\n'
        '  alphaUsage: 1\n  alphaIsTransparency: 0\n  spriteTessellationDetail: -1\n  textureType: %d\n  textureShape: %d\n  singleChannelComponent: 0\n  flipbookRows: 1\n  flipbookColumns: 1\n  maxTextureSizeSet: 0\n  compressionQualitySet: 0\n  textureFormatSet: 0\n  ignorePngGamma: 0\n  applyGammaDecoding: 0\n  swizzle: 50462976\n  cookieLightType: 0\n  platformSettings:\n%s  userData:\n  assetBundleName:\n  assetBundleVariant:\n') % (
        g, get(t, 'enableMipMap'), 0 if nrm else 1, get(t, 'isReadable'), '5' if cube else '6', cube, get(t, 'maxTextureSize'), get(t, 'filterMode'), get(t, 'aniso'), w, w, w, get(t, 'nPOTScale'), mode if ty == '8' else '0', get(t, 'spritePixelsToUnits', '100'), 1 if nrm else 8 if ty == '8' else 0, 2 if cube else 1, ps)
def audio_meta(p, t):
    size = os.path.getsize(p); load = 2 if size > 400000 and p.endswith('.ogg') or size > 4000000 else 1 if size > 60000 else 0 # stream music, keep mid ones packed, unpack short ones
    if os.path.basename(p) in ('metalDetectorSynth.ogg', 'noseInhale.wav', 'xrayTalking.ogg'): load = 0 # scripts play these backwards (negative pitch), which only works unpacked
    return 'fileFormatVersion: 2\nguid: %s\nAudioImporter:\n  externalObjects: {}\n  serializedVersion: 7\n  defaultSettings:\n    serializedVersion: 2\n    loadType: %d\n    sampleRateSetting: 0\n    sampleRateOverride: 44100\n    compressionFormat: 1\n    quality: 0.7\n    conversionMode: 0\n    preloadAudioData: %d\n  platformSettingOverrides: {}\n  forceToMono: 0\n  normalize: 0\n  loadInBackground: 0\n  ambisonic: 0\n  3D: %s\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n' % (get(t, 'guid'), load, load != 2, get(t, '3D'))
# navigation: polygons go beside the project, the editor bakes them
for g, p in path_of.items():
    if '/NavMesh/' in p.replace(A, '') and p.endswith('.asset'):
        V, T, i = navmesh.triangles(rd(p)); wr(OUT + '/JazzNav/' + os.path.basename(p)[:-6] + '.txt', 'i %g %g %g\n' % (i['radius'], i['height'], i['climb']) + ''.join('v %.9g %.9g %.9g\n' % v for v in V) + ''.join('t %d %d %d\n' % x for x in T)); os.remove(p); os.remove(p + '.meta'); cnt['navigation meshes'] += 1
expect = {}
for r, _, fs in os.walk(A):
    for f in sorted(fs):
        p = os.path.join(r, f); x = os.path.splitext(f)[1].lower()
        if '/JazzPort/' in p or '/Plugins/' in p: continue
        if x == '.meta' and os.path.exists(p[:-5]):
            t = rd(p); k = os.path.splitext(p[:-5])[1].lower()
            if os.path.isdir(p[:-5]): continue
            if 'TextureImporter:' in t: wr(p, texture_meta(p[:-5], t)); cnt['pictures'] += 1
            elif 'AudioImporter:' in t: wr(p, audio_meta(p[:-5], t)); cnt['sounds'] += 1
            elif 'NativeFormatImporter:' in t and k != '.renderTexture'.lower() and k != '.prefab':
                m = re.search(r'^--- !u!\d+ &(-?\d+)', rd(p[:-5])[:300], re.M); wr(p, nat_meta(get(t, 'guid'), m[1] if m else 0))
            elif k == '.prefab': wr(p, 'fileFormatVersion: 2\nguid: %s\nPrefabImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n' % get(t, 'guid'))
        elif x == '.meta': os.remove(p)
        elif x in ('.unity', '.prefab'): e = expect.setdefault(os.path.relpath(p, A), {}); scene(p, e); cnt[x] += 1
        elif x == '.rendertexture':
            t = rd(p)
            if 'm_ImageContentsHash' not in t: wr(p, rt_asset(get(t, 'm_Name'), int(get(t, 'm_Width')), int(get(t, 'm_Height')), int(get(t, 'm_DepthFormat')), max(1, int(get(t, 'm_AntiAliasing'))), int(get(t, 'm_FilterMode')), int(get(t, 'm_WrapMode')))); cnt['render textures'] += 1
        elif x in ('.asset', '.mat', '.anim', '.physicmaterial', '.flare', '.guiskin', '.controller', '.state'):
            t = rd(p); k = re.search(r'^--- !u!(\d+) ', t, re.M)[1]; cnt['asset class ' + k] += 1
            if k == '43': t = mesh_upgrade.upgrade(t)[0]
            elif k == '213': t = sprite(t)
            elif k == '91': t = controller(t)
            else:
                t = re.sub(r'^  m_PrefabParentObject: .*\n', NEWHEAD, t, flags=re.M); t = re.sub(r'^  m_PrefabInternal: .*\n', '', t, flags=re.M); t = REF.sub(fixref, t)
                if k == '21': t = material(t)
                elif k == '74': t = anim(t)
            wr(p, t)

# ---- project settings and packages ----
PS = OUT + '/ProjectSettings/'; old = SRC + '/ProjectSettings/'; os.makedirs(PS)
wr(PS + 'ProjectVersion.txt', 'm_EditorVersion: 2022.3.62f3\n')
for f in ('TimeManager.asset', 'AudioManager.asset', 'InputManager.asset'): shutil.copy(old + f, PS)
dm = rd(old + 'DynamicsManager.asset') # scripts expect moved objects to be found at once, as in Unity 4: AutoSyncTransforms
wr(PS + 'DynamicsManager.asset', dm[:dm.index('PhysicsManager:')] + 'PhysicsManager:\n  m_ObjectHideFlags: 0\n  serializedVersion: 13\n' + ''.join('  %s: %s\n' % (k, get(dm, o)) for k, o in (('m_Gravity', 'm_Gravity'), ('m_DefaultMaterial', 'm_DefaultMaterial'), ('m_BounceThreshold', 'm_BounceThreshold'), ('m_DefaultMaxAngularSpeed', 'm_MaxAngularVelocity'), ('m_DefaultSolverIterations', 'm_SolverIterationCount'), ('m_QueriesHitTriggers', 'm_RaycastsHitTriggers'), ('m_LayerCollisionMatrix', 'm_LayerCollisionMatrix'))) +
   '  m_DefaultMaxDepenetrationVelocity: 10\n  m_SleepThreshold: 0.005\n  m_DefaultContactOffset: 0.01\n  m_DefaultSolverVelocityIterations: 1\n  m_QueriesHitBackfaces: 0\n  m_EnableAdaptiveForce: 0\n  m_AutoSimulation: 1\n  m_AutoSyncTransforms: 1\n  m_ReuseCollisionCallbacks: 0\n')
q = rd(old + 'QualitySettings.asset').replace('blendWeights:', 'skinWeights:'); wr(PS + 'QualitySettings.asset', re.sub(r'^    (iPhone|Android|tvOS): \d', r'    \1: 5', q, flags=re.M))
tm = rd(old + 'TagManager.asset'); layers = [m[1].strip() for m in re.finditer(r'^  (?:Builtin|User) Layer \d+:(.*)$', tm, re.M)]; tags = re.search(r'^  tags:\n((?:  - .*\n)*)', tm, re.M)[1]
wr(PS + 'TagManager.asset', tm[:tm.index('TagManager:')] + 'TagManager:\n  serializedVersion: 2\n  tags:\n' + ''.join(l + '\n' for l in tags.split('\n') if l.strip() not in ('', '-')) + '  layers:\n' + ''.join('  - %s\n' % l for l in layers) + tm[tm.index('  m_SortingLayers:'):])
AL = [('7', 'f'), ('15104', 'f'), ('15105', 'f'), ('15106', 'f'), ('10753', 'f'), ('10770', 'f'), ('10783', 'f')]
wr(PS + 'GraphicsSettings.asset', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!30 &1\nGraphicsSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 14\n  m_VideoShadersIncludeMode: 2\n  m_AlwaysIncludedShaders:\n' + ''.join('  - {fileID: %s, guid: 0000000000000000%s000000000000000, type: 0}\n' % x for x in AL) + ''.join('  - {fileID: 4800000, guid: %s, type: 3}\n' % g for g in found) +
   '  m_PreloadedShaders: []\n  m_SpritesDefaultMaterial: {fileID: 10754, guid: 0000000000000000f000000000000000, type: 0}\n  m_CustomRenderPipeline: {fileID: 0}\n  m_TransparencySortMode: 0\n  m_DefaultRenderingPath: 1\n  m_DefaultMobileRenderingPath: 1\n  m_TierSettings: []\n  m_LightmapStripping: 1\n  m_FogStripping: 1\n  m_InstancingStripping: 0\n'
   '  m_LightmapKeepPlain: 1\n  m_LightmapKeepDirCombined: 0\n  m_LightmapKeepDynamicPlain: 0\n  m_LightmapKeepDynamicDirCombined: 0\n  m_LightmapKeepShadowMask: 0\n  m_LightmapKeepSubtractive: 1\n  m_FogKeepLinear: 1\n  m_FogKeepExp: 1\n  m_FogKeepExp2: 1\n  m_LightsUseLinearIntensity: 0\n  m_LightsUseColorTemperature: 0\n')
# WQChapel stands twice in the game's list; Unity 2022 wants different files, and the name must stay the same for scripts
lst = re.findall(r'enabled: (\d)\n    path: (.*)', rd(old + 'EditorBuildSettings.asset')); seen = set(); o = ''
for en, s in lst:
    if s in seen:
        q = s.replace('Scenes/', 'Scenes/Second/'); os.makedirs(os.path.dirname(OUT + '/' + q), exist_ok=True); shutil.copy(OUT + '/' + s, OUT + '/' + q); g = guid_for(q); wr(OUT + '/' + q + '.meta', 'fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData:\n' % g); expect[q[7:]] = expect[s[7:]]; s = q
    else: g = get(rd(OUT + '/' + s + '.meta'), 'guid')
    seen.add(s); o += '  - enabled: %s\n    path: %s\n    guid: %s\n' % (en, s, g)
wr(PS + 'EditorBuildSettings.asset', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!1045 &1\nEditorBuildSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 2\n  m_Scenes:\n' + o + '  m_configObjects: {}\n'); cnt['scenes in the build list'] = len(lst)
wr(PS + 'EditorSettings.asset', '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!159 &1\nEditorSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 11\n  m_SerializationMode: 2\n  m_LineEndingsForNewScripts: 0\n  m_SpritePackerMode: 0\n  m_AsyncShaderCompilation: 1\n')
pk = json.loads(rd(SRC + '/Packages/manifest.json')); pk['dependencies'] = {k: v for k, v in pk['dependencies'].items() if not re.search('analytics|vr$|xr$|cloth|terrain|tilemap|umbra|wind|vehicles|director|physics2d', k)}
pk['dependencies'].update({'com.unity.ugui': '1.0.0', 'com.unity.modules.physics2d': '1.0.0', 'com.unity.modules.umbra': '1.0.0', 'com.unity.modules.terrain': '1.0.0'}); wr(OUT + '/Packages/manifest.json', json.dumps(pk, indent=2) + '\n')
wr(OUT + '/JazzExpected.json', json.dumps({'scenes': [{'path': k, 'navmesh': v.get('navmesh') or '', 'classes': [{'id': int(a), 'count': b} for a, b in v['classes'].items()]} for k, v in sorted(expect.items())]}))
print('done'); [print('  %8d  %s' % (v, k)) for k, v in sorted(cnt.items())]; print('notes'); [print('  %8d  %s' % (v, k)) for k, v in notes.items() if v]
print('shaders without a replacement yet: %d, used by %d materials' % (len(missing), sum(missing.values()))); [print('  %6d  %s' % (v, k)) for k, v in missing.most_common()]

# ---- names Windows and Mac disks can hold: no forbidden signs, and nothing that differs only in upper and lower case ----
for r, ds, fs in os.walk(A):
    seen = set(d.lower() for d in ds)
    assert len(seen) == len(ds), r
    for f in sorted(fs):
        if f.endswith('.meta'): continue
        n = re.sub(r'[<>:"|?*\\]', '_', f); to = r
        if n.lower() in seen: to = r + '/same name'; notes['files moved aside because of their name'] += 1
        seen.add(n.lower())
        if to != r or n != f:
            os.makedirs(to, exist_ok=True); assert not os.path.exists(to + '/' + n), n
            for e in ('', '.meta'):
                if os.path.exists(r + '/' + f + e): os.rename(r + '/' + f + e, to + '/' + n + e)

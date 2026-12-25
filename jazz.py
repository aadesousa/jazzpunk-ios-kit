#!/usr/bin/env python3
"""Turns your own Windows copy of Jazzpunk: Director's Cut into a Unity project for iPhone.

    python3 jazz.py all --game <folder with jazzpunk.exe> --ripper <AssetRipper program> --work <empty folder with 15 GB free>

Steps, each can be run alone: check, export, patch, movies, project, verify. "all" runs them in order. A step that is already done is
skipped; to repeat one, delete its folder in the work folder. Nothing in the game folder is changed, and nothing is uploaded."""
import argparse, hashlib, os, re, shutil, subprocess, sys, time, urllib.error, urllib.parse, urllib.request
KIT = os.path.dirname(os.path.abspath(__file__)); RIPPER = '2.0.0'

def stop(t): sys.exit('\nSTOPPED: ' + t)
def say(t): print('== ' + t, flush=True)
def run(cmd, log=None, ok=(0,), cwd=KIT, env=None):
    r = subprocess.run(cmd, cwd=cwd, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding='utf-8', errors='replace')
    if log: open(log, 'w', encoding='utf-8').write(r.stdout)
    if r.returncode not in ok: print(r.stdout[-3000:]); stop('this command failed: ' + ' '.join(map(str, cmd)))
    return r.stdout
def need(tool, how):
    if not shutil.which(tool): stop('"%s" was not found. %s' % (tool, how))
def done(d): return os.path.exists(os.path.join(d, '.done'))
def finish(d): open(os.path.join(d, '.done'), 'w').close()

checked = False
def check(a):
    """the right game version, whole and unchanged"""
    global checked
    if checked: return
    if not a.game: stop('--game is missing: the folder that holds jazzpunk.exe')
    data = os.path.join(a.game, 'jazzpunk_Data')
    if not os.path.isdir(data):
        for sub in ('windows', 'Windows'):
            if os.path.isdir(os.path.join(a.game, sub, 'jazzpunk_Data')): stop('use the folder inside it: --game "%s"' % os.path.join(a.game, sub))
        stop('no jazzpunk_Data folder in "%s". Only the Windows version works.' % a.game)
    n = 0; wrong = []; gone = []
    for l in open(os.path.join(KIT, 'game_files.sha256'), encoding='utf-8'):
        want, name = l.rstrip('\n').split('  ', 1); p = os.path.join(a.game, name)
        if not os.path.exists(p): gone.append(name); continue
        h = hashlib.sha256()
        with open(p, 'rb') as f:
            for b in iter(lambda: f.read(1 << 20), b''): h.update(b)
        n += 1
        if h.hexdigest() != want: wrong.append(name)
    if gone or wrong:
        for t, l in (('missing', gone), ('different', wrong)):
            if l: print('%s (%d): %s' % (t, len(l), ', '.join(l[:8]) + (' ...' if len(l) > 8 else '')))
        stop('this is not the version of the game the kit was made for. Let Steam verify the files (Properties > Installed Files) and remove mods. If it still differs, the game was updated and the kit has to be adapted.')
    checked = True; say('the game: %d files checked, the right version' % n)

def export(a):
    """AssetRipper reads the whole game once; the numbers it gives are random, so this result is kept"""
    out = os.path.join(a.work, 'export')
    if done(out): say('export: already done'); return
    if not a.ripper or not os.path.isfile(a.ripper): stop('--ripper must name the AssetRipper program itself (AssetRipper.GUI.Free)')
    check(a); v = run([a.ripper, '--version']).split('\n')[0]
    if not re.search(r' %s(\+|$)' % re.escape(RIPPER), v): stop('AssetRipper %s is needed, this is: %s' % (RIPPER, v))
    shutil.rmtree(out, ignore_errors=True); os.makedirs(out); port = a.port; url = 'http://127.0.0.1:%d' % port
    # Assemblies stay DLLs, never decompiled. No TargetVersion on purpose: rewriting 4.7 data as 2022 would zero fields AssetRipper cannot map.
    opt = 'ScriptExportMode=DllExportWithoutRenaming&ScriptContentLevel=Level2&ShaderExportMode=Yaml&TextExportMode=Bytes&BundledAssetsExportMode=DirectExport&AudioExportFormat=Native&ImageExportFormat=Png&LightmapTextureExportFormat=Yaml&SpriteExportMode=Yaml'
    env = dict(os.environ, DOTNET_GCConserveMemory='7', DOTNET_gcServer='0'); env.setdefault('DOTNET_GCHeapHardLimit', '0x2E0000000')
    say('export: AssetRipper is reading the game (2 to 30 minutes, up to 12 GB of memory and swap)')
    with open(os.path.join(out, 'ripper.log'), 'w', encoding='utf-8') as log:
        p = subprocess.Popen([a.ripper, '--headless', '--port', str(port), '--log-path', os.path.join(out, 'ripper-own.log')], stdout=log, stderr=subprocess.STDOUT, env=env, cwd=out)
        class Stay(urllib.request.HTTPRedirectHandler):
            def redirect_request(self, *x): return None
        web = urllib.request.build_opener(urllib.request.ProxyHandler({}), Stay)
        def post(path, body):
            try: web.open(urllib.request.Request(url + path, body.encode(), {'Content-Type': 'application/x-www-form-urlencoded'}), timeout=6 * 3600)
            except urllib.error.HTTPError as e:
                if e.code >= 400: stop('AssetRipper answered %d to %s, see %s' % (e.code, path, log.name))
            except (urllib.error.URLError, ConnectionError, TimeoutError) as e: stop('AssetRipper ended or did not answer (%s): most likely out of memory. See %s' % (e, log.name))
        try:
            for _ in range(60):
                if p.poll() is not None: stop('AssetRipper did not start, see ' + log.name)
                try: web.open(url, timeout=5); break
                except urllib.error.HTTPError: break
                except OSError: time.sleep(1)
            else: stop('AssetRipper does not answer on port %d; try another one with --port' % port)
            post('/Settings/Update', opt); post('/LoadFolder', 'path=' + urllib.parse.quote(os.path.abspath(a.game)))
            post('/Export/UnityProject', 'path=' + urllib.parse.quote(os.path.join(out, 'project')))
        finally:
            p.terminate()
            try: p.wait(20)
            except subprocess.TimeoutExpired: p.kill()
    t = open(os.path.join(out, 'ripper.log'), encoding='utf-8', errors='replace').read()
    if 'OutOfMemory' in t: stop('AssetRipper ran out of memory. Close other programs or add swap space, then try again.')
    if 'Finished post-export' not in t: stop('the export did not finish, see ' + os.path.join(out, 'ripper.log'))
    finish(out); say('export: done')

def patch(a):
    """the port's code is compiled, and the game's assemblies are rewritten to use it"""
    out = os.path.join(a.work, 'patched')
    if done(out): say('patch: already done'); return
    check(a); need('dotnet', 'Install the .NET 10 SDK.')
    if not re.search(r'^10\.', run(['dotnet', '--list-sdks']), re.M): stop('the .NET 10 SDK is needed; "dotnet --list-sdks" does not list one')
    shutil.rmtree(out, ignore_errors=True); os.makedirs(out); b = os.path.join(a.work, 'build'); os.makedirs(b, exist_ok=True); man = os.path.join(a.game, 'jazzpunk_Data', 'Managed')
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1')
    say('patch: compiling the port'); run(['dotnet', 'build', 'compilecheck/shim', '-c', 'Release', '-o', b + '/shim', '-v', 'q'], b + '/shim.log', env=env)
    run(['dotnet', 'build', 'compilecheck/shim', '-c', 'Release', '-p:JazzDefs=UNITY_IOS', '-o', b + '/shim-ios', '-v', 'q'], b + '/shim-ios.log', env=env)
    print(run(['dotnet', 'run', '--project', 'compilecheck/tests'], b + '/tests.log', env=env).strip().split('\n')[-1])
    run(['dotnet', 'publish', 'tools/JazzPatch', '-o', b + '/patcher', '-v', 'q'], b + '/patcher.log', env=env); jp = ['dotnet', b + '/patcher/JazzPatch.dll']
    print(run(jp + ['patch', man, b + '/shim/JazzShim.dll', out], b + '/patch.log', env=env).strip().split('\n')[-1])
    for f in ('Boo.Lang.dll', 'UnityScript.Lang.dll'): shutil.copy(os.path.join(man, f), out)
    print(run(jp + ['shimcheck', out, b + '/shim/JazzShim.dll'], b + '/shimcheck.log', env=env).strip().split('\n')[-1])
    run(jp + ['methods', man, '.'], b + '/methods.txt', env=env)
    if len([f for f in os.listdir(out) if f.endswith('.dll')]) != 12: stop('not all 12 assemblies were made, see ' + b)
    finish(out); say('patch: done')

def movies(a):
    """the game's Theora movies become H.264; picture only, because the game plays their sound from separate files"""
    out = os.path.join(a.work, 'movies')
    if done(out): say('movies: already done'); return
    for t in ('ffmpeg', 'ffprobe'): need(t, 'Install ffmpeg 5.1 or newer.')
    if 'libx264' not in run(['ffmpeg', '-hide_banner', '-encoders']): stop('this ffmpeg has no libx264')
    src = os.path.join(a.work, 'export', 'project', 'ExportedProject', 'Assets')
    if not done(os.path.join(a.work, 'export')): stop('the step "export" comes first')
    shutil.rmtree(out, ignore_errors=True); os.makedirs(out); have = {}
    for r, _, fs in os.walk(src):
        for f in fs:
            if f.endswith('.ogv'): have.setdefault(f[:-4], os.path.join(r, f))
    if len(have) != 15: stop('15 movies expected, %d found in the export' % len(have))
    with open(out + '/jazz_movies.txt', 'w', encoding='utf-8', newline='\n') as idx:
        for n, p in sorted(have.items()):
            run(['ffmpeg', '-nostdin', '-v', 'error', '-y', '-i', p, '-map', '0:v:0', '-an', '-c:v', 'libx264', '-preset', 'slow', '-crf', '17', '-profile:v', 'high', '-pix_fmt', 'yuv420p', '-fps_mode', 'passthrough', '-g', '30', '-movflags', '+faststart', '%s/%s.mp4' % (out, n)])
            idx.write('%s\t%s\n' % (n, run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', p]).strip()))
    finish(out); say('movies: %d converted' % len(have))

def project(a):
    """everything together becomes the Unity 2022.3 project"""
    for d in ('export', 'patched', 'movies'):
        if not done(os.path.join(a.work, d)): stop('the step "%s" comes first' % {'patched': 'patch'}.get(d, d))
    out = os.path.join(a.work, 'project')
    if done(out): say('project: already done'); return
    if os.path.exists(out): shutil.rmtree(out)
    need('ffmpeg', 'Install ffmpeg 5.1 or newer.'); say('project: building (a few minutes)')
    t = run([sys.executable, '-I', 'tools/build_project.py', a.work + '/export/project/ExportedProject', a.work + '/patched', a.work + '/movies', out], a.work + '/project.log'); print(t[t.rfind('shaders without'):].strip())
    finish(out); verify(a); say('project: done. Open or build this folder with Unity 2022.3.62f3: ' + out)

def verify(a):
    """every reference points at something, and every script a scene names exists"""
    out = os.path.join(a.work, 'project')
    if not done(out): stop('the step "project" comes first')
    print(run([sys.executable, '-I', 'tools/check_project.py', out], a.work + '/check_project.log').strip().split('\n')[-1])
    print(run([sys.executable, '-I', 'tools/check_scripts.py', out, a.work + '/build/methods.txt'], a.work + '/check_scripts.log').strip().split('\n')[-1])
    say('checks: passed')

STEPS = {f.__name__: f for f in (check, export, patch, movies, project, verify)}
if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('step', choices=['all'] + list(STEPS)); p.add_argument('--game', help='the folder with jazzpunk.exe'); p.add_argument('--ripper', help='the program AssetRipper.GUI.Free, version ' + RIPPER)
    p.add_argument('--work', help='where everything is made'); p.add_argument('--port', type=int, default=18777, help='local port AssetRipper listens on (18777)')
    a = p.parse_args()
    if sys.version_info < (3, 9): stop('Python 3.9 or newer is needed')
    if os.name == 'nt': stop('run this part in WSL (Ubuntu on Windows), on Linux or on a Mac; see README.md')
    for k in ('game', 'ripper', 'work'):
        if getattr(a, k): setattr(a, k, os.path.abspath(os.path.expanduser(getattr(a, k))))
    if a.step != 'check':
        if not a.work: stop('--work is missing: a folder with 15 GB free')
        if a.work.startswith(KIT + os.sep): stop('the work folder must be outside the kit')
        if a.game and (a.work + os.sep).startswith(a.game + os.sep): stop('the work folder must be outside the game folder')
        os.makedirs(a.work, exist_ok=True)
        if not done(a.work + '/project') and shutil.disk_usage(a.work).free < 8e9: stop('less than 8 GB free in ' + a.work)
    for f in ([STEPS[s] for s in ('check', 'export', 'patch', 'movies', 'project')] if a.step == 'all' else [STEPS[a.step]]): f(a)

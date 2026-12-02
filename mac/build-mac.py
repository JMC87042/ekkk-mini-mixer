from pathlib import Path
import os,stat,zipfile,plistlib,shutil,hashlib,struct,json
import argparse,subprocess,urllib.request
parser=argparse.ArgumentParser(description="Build a complete EKKK Mini Mixer macOS ZIP from source")
parser.add_argument('--arch',choices=['arm64','x64'],required=True)
parser.add_argument('--output',type=Path)
parser.add_argument('--work',type=Path)
parser.add_argument('--dotnet',default='dotnet')
args=parser.parse_args()
r=Path(__file__).resolve().parents[1]
output=(args.output or r/'dist').resolve();output.mkdir(parents=True,exist_ok=True)
base=(args.work or output/'mac-build'/args.arch).resolve();base.mkdir(parents=True,exist_ok=True)
nuget=Path(os.environ.get('NUGET_PACKAGES',str(Path.home()/'.nuget/packages')))
subprocess.run(['npm','ci','--omit=dev','--ignore-scripts','--no-audit','--no-fund'],cwd=r/'mac',check=True)
subprocess.run([args.dotnet,'publish',str(r/'mac/tts/Ekkk.MacTts.csproj'),'-c','Release','-r','osx-'+args.arch,'--self-contained','true','-o',str(base/('backend-'+args.arch))],cwd=r,check=True)
version='45.5.0';url=f'https://github.com/electron/electron/releases/download/v{version}/'
sums=urllib.request.urlopen(url+'SHASUMS256.txt',timeout=60).read().decode()
expected={line.split()[-1].lstrip('*'):line.split()[0] for line in sums.splitlines()}
name=f'electron-v{version}-darwin-{args.arch}.zip';download=base/name
if not download.exists() or hashlib.sha256(download.read_bytes()).hexdigest()!=expected[name]:
 with urllib.request.urlopen(url+name,timeout=120) as response,download.open('wb') as target:shutil.copyfileobj(response,target)
if hashlib.sha256(download.read_bytes()).hexdigest()!=expected[name]:raise RuntimeError('Electron SHA256 mismatch')

def extract(z,d):
 for f in z.infolist():
  target=d/f.filename
  if not target.resolve().is_relative_to(d.resolve()):raise ValueError('Invalid archive path')
  mode=f.external_attr>>16
  if f.is_dir():target.mkdir(parents=True,exist_ok=True);continue
  target.parent.mkdir(parents=True,exist_ok=True)
  if stat.S_ISLNK(mode):target.symlink_to(z.read(f).decode())
  else:target.write_bytes(z.read(f));target.chmod((mode&0o777) or 0o644)
def archive(directory,destination):
 with zipfile.ZipFile(destination,'w',zipfile.ZIP_DEFLATED,6) as z:
  for p in sorted(directory.rglob('*')):
   name=p.relative_to(directory).as_posix()
   if p.is_symlink():
    i=zipfile.ZipInfo(name);i.create_system=3;i.external_attr=(stat.S_IFLNK|0o777)<<16;z.writestr(i,os.readlink(p))
   elif p.is_file():z.write(p,name)
for arch in [args.arch]:
 d=base/f'package-{arch}'
 if d.exists():shutil.rmtree(d)
 d.mkdir()
 with zipfile.ZipFile(base/f'electron-v45.5.0-darwin-{arch}.zip') as z:extract(z,d)
 app=d/'Electron.app';app.rename(d/'EKKK Mini Mixer.app');app=d/'EKKK Mini Mixer.app'
 c=app/'Contents';p=plistlib.loads((c/'Info.plist').read_bytes())
 p.update(CFBundleDisplayName='EKKK Mini Mixer',CFBundleName='EKKK Mini Mixer',CFBundleIdentifier='org.ekkkminimixer.desktop',CFBundleExecutable='EKKK Mini Mixer',CFBundleShortVersionString='1.0.0',CFBundleVersion='1.0.6',CFBundleIconFile='ekkk.icns',NSHumanReadableCopyright='Independent EKKK Mini Mixer companion; third-party licenses included.')
 (c/'Info.plist').write_bytes(plistlib.dumps(p))
 (c/'MacOS/Electron').rename(c/'MacOS/EKKK Mini Mixer')
 shutil.rmtree(c/'_CodeSignature',ignore_errors=True)
 resources=c/'Resources'
 shutil.rmtree(resources/'default_app.asar',ignore_errors=True) if (resources/'default_app.asar').is_dir() else (resources/'default_app.asar').unlink(missing_ok=True)
 payload=resources/'app';payload.mkdir()
 for f in ['main.cjs','preload.cjs','logic.mjs','bridge.mjs','models.mjs','package.json','package-lock.json']:shutil.copy2(r/'mac'/f,payload/f)
 for name in ['ui','node_modules']:shutil.copytree(r/'mac'/name,payload/name)
 for name in ['extension','licenses']:shutil.copytree(r/name,payload/name)
 shutil.copy2(r/'LICENSE',payload/'licenses/APP-LICENSE.txt');shutil.copy2(r/'models.lock.json',payload/'models.lock.json');shutil.copy2(r/'src/Ekkk.App/youtube.html',payload/'youtube.html');shutil.copy2(r/'src/Ekkk.App/Assets/Ekkk-180.png',payload/'icon.png')
 png=(r/'src/Ekkk.App/Assets/Ekkk-64.png').read_bytes();icns=b'icp6'+struct.pack('>I',len(png)+8)+png
 (resources/'ekkk.icns').write_bytes(b'icns'+struct.pack('>I',len(icns)+8)+icns)
 shutil.copytree(base/f'backend-{arch}',resources/'tts')
 for f in (resources/'tts').glob('*.pdb'):f.unlink()
 # Include platform-specific .NET runtime notices as well as the shared notices.
 for package in ['microsoft.netcore.app.runtime.osx-'+arch]:
  runtime=json.loads((base/f'backend-{arch}'/'Ekkk.MacTts.runtimeconfig.json').read_text())
  framework=next(f for f in runtime['runtimeOptions']['includedFrameworks'] if f['name']=='Microsoft.NETCore.App')
  version=nuget/package/framework['version']
  for f in version.iterdir():
   if f.is_file() and ('LICENSE' in f.name.upper() or 'THIRD-PARTY' in f.name.upper()):shutil.copy2(f,payload/'licenses'/(package+'-'+f.name))
 shutil.copy2(d/'LICENSE',payload/'licenses/Electron-LICENSE.txt') if (d/'LICENSE').exists() else None
 shutil.copy2(d/'LICENSES.chromium.html',payload/'licenses/Electron-Chromium-LICENSES.html')
 for f in list(d.iterdir()):
  if f.is_file():f.unlink()
 script=(r/'mac/Install.command').read_text().replace('__ARCH__',arch);(d/'Install.command').write_text(script);(d/'Install.command').chmod(0o755)
 shutil.copy2(r/'mac/README.ko.txt',d/'README.ko.txt')
 sums=[]
 for f in sorted(app.rglob('*')):
  if f.is_file() and not f.is_symlink():sums.append(hashlib.sha256(f.read_bytes()).hexdigest()+'  '+f.relative_to(d).as_posix())
 (d/'SHA256SUMS.txt').write_text('\n'.join(sums)+'\n')
 out=output/f'EKKK-Mini-Mixer-1.0.0-Full-Mac-{arch}-Hotfix6.zip';archive(d,out)
 with zipfile.ZipFile(out) as z:
  assert z.testzip() is None
  assert z.getinfo('Install.command').external_attr>>16&0o111
  links=[f for f in z.infolist() if stat.S_ISLNK(f.external_attr>>16)]
  assert len(links)>5
 print(arch,out.stat().st_size,'bytes;',len(sums),'hashed files;',len(links),'framework links preserved',flush=True)

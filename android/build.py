"""Build a signed standalone APK using Google's checked SDK packages and the local JDK."""
import hashlib
import json
import os
import re
from pathlib import Path
import secrets
import shutil
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parent
os.chdir(ROOT)
JDK = Path(os.environ.get('OUC_JDK') or os.environ['JAVA_HOME']) / 'bin'
BT = Path('tools/android-15')
ANDROID = Path('tools/android-35/android.jar')
BUILD = Path('build')
DIST = Path('dist')
for d in [BUILD, DIST, BUILD/'classes', BUILD/'dex', BUILD/'generated', Path('signing')]:
    d.mkdir(parents=True, exist_ok=True)

def run(*args):
    print('Running:', Path(str(args[0])).name, flush=True)
    result = subprocess.run([str(a) for a in args], capture_output=True, encoding='utf-8', errors='replace')
    if result.stdout: print(result.stdout)
    if result.stderr: print(result.stderr)
    result.check_returncode()
    return result.stdout

run(BT/'aapt2.exe', 'compile', '--dir', 'res', '-o', BUILD/'resources.zip')
run(BT/'aapt2.exe', 'link', '-o', BUILD/'resources.apk', '-I', ANDROID,
    '--manifest', 'AndroidManifest.xml', '--java', BUILD/'generated', BUILD/'resources.zip')
sources = sorted(Path('src').rglob('*.java')) + sorted((BUILD/'generated').rglob('*.java'))
run(JDK/'javac.exe', '--release', '8', '-encoding', 'UTF-8', '-classpath', ANDROID, '-d', BUILD/'classes', *sources)
with zipfile.ZipFile(BUILD/'classes.jar', 'w') as z:
    for f in (BUILD/'classes').rglob('*.class'):
        z.write(f, f.relative_to(BUILD/'classes').as_posix())
run(JDK/'java.exe', '-cp', BT/'lib/d8.jar', 'com.android.tools.r8.D8', '--release', '--min-api', '26', '--lib', ANDROID,
    '--output', BUILD/'dex', BUILD/'classes.jar')
shutil.copyfile(BUILD/'resources.apk', BUILD/'unsigned.apk')
with zipfile.ZipFile(BUILD/'unsigned.apk', 'a') as z:
    for f in (BUILD/'dex').glob('*.dex'): z.write(f, f.name, compress_type=zipfile.ZIP_STORED)
run(BT/'zipalign.exe', '-f', '-p', '4', BUILD/'unsigned.apk', BUILD/'aligned.apk')
key = Path('signing/release.p12')
password = Path('signing/password.txt')
if not key.exists():
    if not password.exists(): password.write_text(secrets.token_urlsafe(36), encoding='utf-8')
    run(JDK/'keytool.exe', '-genkeypair', '-keystore', key, '-storepass:file', password,
        '-alias', 'ouc-electricity', '-keyalg', 'RSA', '-keysize', '3072', '-validity', '10000',
        '-dname', 'CN=Haiyuan Electricity Personal App', '-storetype', 'PKCS12')
run(JDK/'java.exe', '-jar', BT/'lib/apksigner.jar', 'sign', '--ks', key, '--ks-pass', 'file:'+str(password),
    '--ks-key-alias', 'ouc-electricity', '--v1-signing-enabled', 'false', '--v2-signing-enabled', 'true',
    '--v3-signing-enabled', 'true', '--v4-signing-enabled', 'false', '--out', DIST/'westcoast-electricity-v1.3.2.apk', BUILD/'aligned.apk')
verification = run(JDK/'java.exe', '-jar', BT/'lib/apksigner.jar', 'verify', '--verbose', '--print-certs', DIST/'westcoast-electricity-v1.3.2.apk')
alignment = run(BT/'zipalign.exe', '-c', '-v', '4', DIST/'westcoast-electricity-v1.3.2.apk')
badging = run(BT/'aapt2.exe', 'dump', 'badging', DIST/'westcoast-electricity-v1.3.2.apk')
(DIST/'verification.txt').write_text(verification+'\n'+alignment+'\n'+badging, encoding='utf-8')
apk = DIST/'westcoast-electricity-v1.3.2.apk'
assert "package: name='cn.local.ouc.electricity504'" in badging
assert "uses-permission: name='android.permission.INTERNET'" in badging
permissions=set(re.findall(r"uses-permission: name='([^']+)'",badging))
assert permissions == {'android.permission.INTERNET','android.permission.ACCESS_NETWORK_STATE',
                       'android.permission.POST_NOTIFICATIONS','android.permission.VIBRATE','android.permission.RECEIVE_BOOT_COMPLETED'}, permissions
with zipfile.ZipFile(apk) as z:
    assert z.testzip() is None
    assert {'AndroidManifest.xml', 'classes.dex', 'resources.arsc'}.issubset(z.namelist())
    assert not any(x.startswith('lib/') for x in z.namelist())
summary = {'file':apk.name,'bytes':apk.stat().st_size,'sha256':hashlib.sha256(apk.read_bytes()).hexdigest(),
           'minAndroid':'8.0','targetSdk':35,'physicalDeviceTested':False}
(DIST/'build-info.json').write_text(json.dumps(summary,indent=2),encoding='utf-8')
shutil.copyfile(apk, DIST/'西海岸宿舍电量查询-v1.3.2.apk')
print(json.dumps(summary,indent=2))

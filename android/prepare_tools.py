import concurrent.futures
import hashlib
import json
import pathlib
import urllib.request
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent
SDK = ROOT / 'tools'
SDK.mkdir(exist_ok=True)
packages = json.loads((ROOT/'toolchain-packages.json').read_text(encoding='utf-8'))

def download(p):
    dest = SDK / p['url'].rsplit('/', 1)[1]
    if not dest.exists() or hashlib.sha1(dest.read_bytes()).hexdigest() != p['sha1']:
        print('Downloading', p['package'], flush=True)
        with urllib.request.urlopen(p['url'], timeout=90) as r, dest.open('wb') as f:
            while b := r.read(1024*1024):
                f.write(b)
    assert hashlib.sha1(dest.read_bytes()).hexdigest() == p['sha1'], 'Checksum mismatch'
    with zipfile.ZipFile(dest) as z:
        for n in z.namelist():
            if not (SDK/n).resolve().is_relative_to(SDK.resolve()):
                raise ValueError('Unsafe archive member')
        z.extractall(SDK)
    print('Verified and extracted', p['package'], flush=True)

with concurrent.futures.ThreadPoolExecutor(max_workers=2) as executor:
    list(executor.map(download, packages))

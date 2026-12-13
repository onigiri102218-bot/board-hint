import base64, hashlib, json, os, subprocess, datetime

ROOT = os.path.abspath('.')
BUNDLE = os.path.join(ROOT, 'board-hint.bundle')
OUT = os.path.join(ROOT, 'board-hint-source.json')

def run(args):
    return subprocess.check_output(args, cwd=ROOT, text=True, encoding='utf-8', errors='replace').strip()

def git(*args):
    return run(['git'] + list(args))

def sha256(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()

TRACKED = [p.replace('\\', '/') for p in git('ls-files').splitlines() if p.strip()]
TEXT_EXT = {'.cs','.ps1','.py','.md','.txt','.xml','.manifest','.config','.ini','.example','.json','.yml','.yaml','.gitignore','.iss','.h','.c','.cpp'}
TEXT_NAMES = {'LICENSE','COPYING','.gitignore','README','NOTICE'}
BINARY_EXT = {'.exe','.dll','.ico','.png','.bmp','.jpg','.jpeg','.webp','.zip','.msix','.onnx','.gz','.pfx','.cer'}

files, binaries = [], []
for rel in TRACKED:
    path = os.path.join(ROOT, rel)
    if not os.path.isfile(path):
        continue
    ext = os.path.splitext(rel)[1].lower()
    name = os.path.basename(rel)
    if ext in TEXT_EXT or name in TEXT_NAMES:
        try:
            with open(path, 'r', encoding='utf-8', errors='replace') as f:
                content = f.read()
        except Exception:
            binaries.append({'path': rel, 'bytes': os.path.getsize(path), 'sha256': sha256(path)})
            continue
        files.append({
            'path': rel,
            'language': {'.cs':'csharp','.ps1':'powershell','.py':'python','.md':'markdown','.txt':'text','.xml':'xml','.manifest':'xml','.ini':'ini','.example':'ini','.json':'json','.yml':'yaml','.yaml':'yaml','.iss':'inno'}.get(ext, 'text'),
            'bytes': len(content.encode('utf-8')),
            'sha256': sha256(path),
            'content': content,
        })
    else:
        binaries.append({'path': rel, 'bytes': os.path.getsize(path), 'sha256': sha256(path)})

with open(BUNDLE, 'rb') as f:
    bundle_bytes = f.read()
bundle_b64 = base64.b64encode(bundle_bytes).decode('ascii')

remote = git('remote', '-v')
status = git('status', '--porcelain=v1')
log = git('log', '-1', '--format=%H%n%an%n%ae%n%ad%n%s', '--date=iso')
log_lines = log.splitlines()
branch = git('rev-parse', '--abbrev-ref', 'HEAD')
commit = git('rev-parse', 'HEAD')

doc = {
    'schema': 'boardhint.source-export/v1',
    'generatedAt': datetime.datetime.now().astimezone().isoformat(timespec='seconds'),
    'project': {
        'name': 'Board Hint / 黑棋落点助手',
        'version': '1.0.0',
        'description': 'Windows Chinese-chess/board hint assistant with resident C# ONNX recognition, a 4-corner visual calibration wizard with live 9x10 preview and per-cell correction, legal-move/turn tracking, local Px0 GPU analysis, and a modern Chinese WinForms main page.',
        'platform': 'Windows 10 2004+/11 x64',
        'runtime': '.NET Framework 4.8; optional Python 3.14 + onnxruntime/opencv/pandas for OCR',
        'licenses': 'MIT for this project; third-party notices in packaging/THIRD_PARTY_NOTICES.txt',
    },
    'repository': {
        'kind': 'git',
        'localPath': ROOT,
        'branch': branch,
        'commit': commit,
        'commitSubject': log_lines[4] if len(log_lines) > 4 else '',
        'author': log_lines[1] if len(log_lines) > 1 else '',
        'committedAt': log_lines[3] if len(log_lines) > 3 else '',
        'remote': remote if remote else None,
        'workingTreeClean': status == '',
        'trackedFiles': len(TRACKED),
        'textSourceFiles': len(files),
        'binaryFiles': len(binaries),
        'reconstruct': [
            'Decode repository.bundle.base64 to a file named board-hint.bundle.',
            'git clone board-hint.bundle board-hint',
            'cd board-hint',
            'Run the build section commands.',
        ],
    },
    'build': {
        'build': '.\\build.ps1',
        'test': '.\\build.ps1 -Test',
        'desktopTest': '.\\build.ps1 -DesktopTest',
        'package': '.\\package.ps1',
        'engineSetup': '.\\tools\\setup-px0.ps1',
        'ocrSetup': '.\\tools\\setup-cchess-ocr.ps1',
        'outputs': ['dist\\黑棋落点助手.exe', 'release\\BoardHint-1.0.0-portable.zip', 'release\\msix\\BoardHint-1.0.0.msix'],
    },
    'thirdParty': [
        {'name': 'px0', 'url': 'https://github.com/official-pikafish/px0', 'license': 'GPL-3.0'},
        {'name': 'PXZero network', 'url': 'https://github.com/official-pikafish/pxzero-networks', 'license': 'CC0-1.0'},
        {'name': 'ONNX Runtime', 'url': 'https://github.com/microsoft/onnxruntime', 'license': 'MIT'},
        {'name': 'TheOne1006/chinese-chess-recognition', 'url': 'https://github.com/TheOne1006/chinese-chess-recognition', 'license': 'Apache-2.0'},
        {'name': 'ChineseChess-AlphaZero', 'url': 'https://github.com/liuxiaoyu1102/ChineseChess-AlphaZero', 'license': 'MIT'},
    ],
    'files': sorted(files, key=lambda x: x['path'].lower()),
    'binaryFiles': sorted(binaries, key=lambda x: x['path'].lower()),
    'models': [
        {'path': 'models/' + name, 'bytes': os.path.getsize(os.path.join(ROOT, 'models', name)), 'sha256': sha256(os.path.join(ROOT, 'models', name))}
        for name in sorted(os.listdir(os.path.join(ROOT, 'models')))
        if os.path.isfile(os.path.join(ROOT, 'models', name))
    ] if os.path.isdir(os.path.join(ROOT, 'models')) else [],
    'bundle': {
        'file': 'board-hint.bundle',
        'format': 'git bundle --all',
        'bytes': len(bundle_bytes),
        'sha256': hashlib.sha256(bundle_bytes).hexdigest(),
        'base64': bundle_b64,
    },
    'knownLimitations': [
        'The first launch requires one visual four-corner calibration and a side/turn choice; the wizard is modal and hides the home while open.',
        'The classifier is 10x9 Chinese chess only; other listed board sizes are not used by the ONNX path.',
        'A rotated/left-side board (90 degrees) is not reliably supported; the classifier expects an upright 10x9 board.',
        'Pieces covered by the game UI (usually the bottom rank) cannot be recovered without a prior board or manual correction.',
        'Low-confidence or structurally invalid boards stop hints and open the correction window; no illegal-move guarantee is made for a deliberately edited wrong board.',
        'The portable package is about 282 MB because it bundles px0, the network and the ONNX models; the MSIX is not included in this export.',
        'The repository has no configured git remote; the included bundle is the complete portable repository.',
    ],
}

with open(OUT, 'w', encoding='utf-8') as f:
    json.dump(doc, f, ensure_ascii=False, indent=2)

print('wrote', OUT, os.path.getsize(OUT), 'bytes')
print('text files', len(files), 'binary files', len(binaries), 'bundle', len(bundle_bytes))
print('commit', commit, 'branch', branch, 'clean', status == '')

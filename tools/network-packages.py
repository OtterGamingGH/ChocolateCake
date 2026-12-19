"""Install the three pinned network archives in an existing VitaSDK."""
import hashlib,json,os,subprocess,tempfile
from pathlib import Path
sdk=Path(os.environ['VITASDK'])
if not (sdk/'arm-vita-eabi/lib').is_dir():raise SystemExit('Set VITASDK to an installed SDK')
with tempfile.TemporaryDirectory() as temp:
    for pkg in json.loads(Path(__file__).with_suffix('.json').read_text()):
        path=Path(temp)/pkg['name']
        subprocess.run(['curl','-fsSL','--retry','2',pkg['url'],'-o',path],check=True)
        if hashlib.sha256(path.read_bytes()).hexdigest()!=pkg['sha256']:raise ValueError(pkg['name'])
        subprocess.run(['tar','-xf',path,'-C',sdk,'arm-vita-eabi'],check=True)

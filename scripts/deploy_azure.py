"""Envia a pasta publicada (dotnet publish -c Release -o <pasta>) para o Azure via Zip Deploy.

Uso: python scripts/deploy_azure.py <pasta_publicada> <arquivo.PublishSettings> [arquivo.zip]

O .PublishSettings (baixado do portal do Azure) tem a senha: NUNCA colocar no repositorio.
Usa o perfil "ZipDeploy". Nao imprime usuario nem senha.
"""
import base64, os, sys, urllib.request, urllib.error, zipfile
import xml.etree.ElementTree as ET

if len(sys.argv) < 3:
    sys.exit(__doc__)
pub, settings = sys.argv[1], sys.argv[2]
zip_path = sys.argv[3] if len(sys.argv) > 3 else os.path.join(os.path.dirname(os.path.abspath(pub)), "azure.zip")

# ZIP = web.config + wwwroot, sem as copias .br/.gz (o IIS do App Service nao as usa)
if os.path.exists(zip_path):
    os.remove(zip_path)
n = 0
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    z.write(os.path.join(pub, "web.config"), "web.config")
    for raiz, _, arquivos in os.walk(os.path.join(pub, "wwwroot")):
        for a in arquivos:
            if a.endswith((".br", ".gz")):
                continue
            caminho = os.path.join(raiz, a)
            z.write(caminho, os.path.relpath(caminho, pub).replace("\\", "/"))
            n += 1
print("zip:", n + 1, "arquivos,", round(os.path.getsize(zip_path) / 1e6, 1), "MB", flush=True)

perfil = next(p for p in ET.parse(settings).getroot() if p.get("publishMethod") == "ZipDeploy")
auth = "Basic " + base64.b64encode(f"{perfil.get('userName')}:{perfil.get('userPWD')}".encode()).decode()
req = urllib.request.Request(f"https://{perfil.get('publishUrl')}/api/zipdeploy?isAsync=false",
                             data=open(zip_path, "rb").read(), method="POST",
                             headers={"Authorization": auth, "Content-Type": "application/zip"})
try:
    with urllib.request.urlopen(req, timeout=900) as r:
        print("zipdeploy:", r.status, flush=True)
except urllib.error.HTTPError as e:
    sys.exit(f"erro {e.code}: {e.read()[:300].decode('utf-8', 'replace')}")

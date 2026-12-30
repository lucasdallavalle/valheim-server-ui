from pathlib import Path
import hashlib,json,zipfile
old=Path('release/EnfermeirosDoSus-1.2.1-Modpack-Thunderstore-Deathsquito.zip')
with zipfile.ZipFile(old) as z:
    files={k:z.read(k) for k in z.namelist()}
m=json.loads(files['manifest.json'])
assert m['name']=='EnfermeirosDoSus' and len(m['dependencies'])==15
m['version_number']='1.5.1'
m['description']='Valheim client modpack with session-based achievement settings, local cinematic encounters, server-controlled crafting range, combat tuning and equipment settings.'
files['manifest.json']=json.dumps(m,indent=2).encode()
readme=files['README.md'].decode().replace('1.2.0','1.5.1').replace('## Client installation','''## Correção de conexão 1.5.1

O Mundo Craft Sync agora informa a versão ao servidor mesmo em perfis opcionais. Compatível com servidores 1.5.0. Feche o Valheim antes de atualizar o perfil.

## Conquistas da Steam

A v26 aceita a opção de conquistas da VPS enquanto o jogador está conectado. Não modifica a preferência salva no personagem. Os objetivos e a dificuldade exigidos continuam valendo.

## Eventos

O pacote inclui falas identificadas por personagem e efeitos sonoros para os 18 eventos do painel. Inclui a Campanha de Vacinação, as visões de galinhas, o Atendimento de Emergência, a Experiência de Quase Morte e a Ascensão cinematográfica de Dalinha. Requer um servidor com o agente compatível. Não há eventos automáticos deste pacote em mundos sem o agente.

A Ascensão pode movimentar a câmera, reproduzir sons e impedir temporariamente ataques e deslocamentos. Use F8 para sair dos efeitos locais e recuperar os controles. O julgamento e o retorno continuam sob controle do servidor.

## Client installation''').replace('## Mods','''Version 1.5.1 supports server-directed encounters. The ritual can temporarily restrict movement, play sounds and move the camera. F8 dismisses local effects and releases controls. Server-side rules and return trips remain in effect.

## Mods''')
files['README.md']=readme.encode()
dll=Path('MundoCraftSync.dll').read_bytes()
assert 'EDS.Scene24'.encode('utf-16le') in dll, 'Rebuild the cinematic plugin first'
assert b'set_ModRequirementMode' in dll and '1.5.1'.encode('utf-16le') in dll
assert 'AllowSteamAchievements'.encode('utf-16le') in dll
files['BepInEx/plugins/MundoCraftSync.dll']=dll
client='EnfermeirosDoSus-1.5.1-Cliente.zip'
pack='EnfermeirosDoSus-1.5.1-Modpack-Thunderstore.zip'
note="""EnfermeirosDoSus v26
Feche o Valheim. Se já usa o perfil v22, mantenha o perfil.
Para uma instalação nova, importe MundoFeraDimais-v26.r2z no gerenciador antes de extrair este ZIP.
Extraia BepInEx na pasta do perfil substituindo a DLL antiga. Mantenha apenas uma cópia de MundoCraftSync.dll.
Se usa o modpack da Thunderstore, prefira um perfil novo para a instalação manual e evite misturar versões.
Abra pelo gerenciador e confira Mundo Craft Sync 1.5.1 no log.
F8 interrompe os efeitos e libera os controles locais. Não cancela o evento no servidor.
"""
profile='MundoFeraDimais-v26.r2z'
with zipfile.ZipFile('release/MundoFeraDimais-v22.r2z') as z:
    raw=z.read('export.r2x').decode()
import re
raw=re.sub(r'(?ms)^  - name: jg224-[^\n]+\n.*?(?=^  - name: |\Z)','',raw).replace('MundoFeraDimais-v22','MundoFeraDimais-v26')
assert raw.count('  - name: ')==15 and all(dep.rsplit('-',1)[0] in raw for dep in m['dependencies'])
cfg='config/randyknapp.mods.equipmentandquickslots.cfg'
for name,content in [(pack,files),(client,{'BepInEx/plugins/Local-MundoCraftSync/MundoCraftSync.dll':dll,'LEIA-ME.txt':note.encode('utf-8-sig')}),(profile,{'export.r2x':raw.encode(),cfg:files['BepInEx/'+cfg]})]:
    with zipfile.ZipFile(name,'w',compression=8) as z:
        for path,blob in content.items():
            z.writestr(path,blob)
    with zipfile.ZipFile(name) as z:
        assert z.testzip() is None and all(z.read(k)==v for k,v in content.items())
    print(name,hashlib.sha256(Path(name).read_bytes()).hexdigest())

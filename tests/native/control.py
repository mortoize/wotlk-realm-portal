"""Private Monster operator bridge. Run only with its existing authorized WSL checkout.

No credentials are stored here. Mutation targets must have been registered by this
test run, must match RP + 12 hex digits, and must not exist in the saved baseline.
The portal itself never receives these operator privileges.
"""
import base64
import json
import os
import sys
from pathlib import Path

deployment = Path(os.environ.get('WOTLK_DEPLOYMENT', '/home/titanic/Development/WotLK/wotlk-deployment'))
sys.path.insert(0, str(deployment / 'local/economy-20261212'))
import common

payload = base64.b64encode(sys.stdin.buffer.read()).decode()
probe = base64.b64encode((Path(__file__).parent / 'srp_probe.py').read_bytes()).decode()
remote = r'''
import base64,json,re,subprocess,urllib.request,urllib.error,xml.etree.ElementTree as ET,os
from pathlib import Path
data=json.loads(base64.b64decode('PAYLOAD'))
stage=Path('/root/wotlk/local/deployments/realmportal-foundations-20261214')
baseline=json.loads((stage/'before.json').read_text())
registry=stage/'native-test-accounts.json'
owned=json.loads(registry.read_text()) if registry.exists() else {}
MYSQL=MYSQL_SOURCE
def rows(query):
 r=subprocess.run(MYSQL,input=query,text=True,capture_output=True,timeout=30)
 if r.returncode:
  diagnostic=stage/'last-sql-error.log';diagnostic.write_text(r.stderr);os.chmod(diagnostic,0o600);raise RuntimeError('Operator SQL failed; inspect private server diagnostics')
 lines=r.stdout.splitlines()
 return [dict(zip(lines[0].split('\t'),line.split('\t'))) for line in lines[1:]] if lines else []
def soap(command):
 cfg=json.loads(Path('/root/wotlk/local/secrets/portal-functions.json').read_text())['Native']['Realms'][0]
 envelope=ET.Element('{http://schemas.xmlsoap.org/soap/envelope/}Envelope');body=ET.SubElement(envelope,'{http://schemas.xmlsoap.org/soap/envelope/}Body');method=ET.SubElement(body,'{urn:AC}executeCommand');ET.SubElement(method,'command').text=command
 req=urllib.request.Request('http://172.20.6.3:7878',data=ET.tostring(envelope),headers={'Content-Type':'text/xml','SOAPAction':'urn:AC#executeCommand','Authorization':'Basic '+base64.b64encode((cfg['SoapUsername']+':'+cfg['SoapPassword']).encode()).decode()})
 with urllib.request.urlopen(req,timeout=45) as response:
  xml=ET.fromstring(response.read());return next(e.text for e in xml.iter() if e.tag.split('}')[-1]=='result')

action=data['action']
if action=='api':
 path=data['path'];assert path.startswith('/') and not path.startswith('//') and '..' not in path
 assert data['method'] in ('GET','POST')
 headers=data.get('headers',{})
 if headers.get('X-Portal-Service-Key')=='operator-internal-key':headers['X-Portal-Service-Key']=json.loads(Path('/root/wotlk/local/secrets/portal-functions.json').read_text())['BackendServiceKey']
 headers['Content-Type']='application/json'
 body=json.dumps(data['data']).encode() if 'data' in data else None
 request=urllib.request.Request('http://172.20.6.20:8080/api/v1'+path,data=body,headers=headers,method=data['method'])
 try:
  with urllib.request.urlopen(request,timeout=55) as response:result={'status':response.status,'body':json.load(response)}
 except urllib.error.HTTPError as error:result={'status':error.code,'body':json.load(error)}
 print(json.dumps(result))
elif action=='cleanup':
 removed=[]
 for name,account_id in list(owned.items()):
  assert re.fullmatch(r'RP[0-9A-F]{12}',name) and str(account_id) not in baseline['account_identity_sha256']
  cfg=json.loads(Path('/root/wotlk/local/secrets/portal-functions.json').read_text())
  jobs=set()
  if cfg.get('PortalData',{}).get('Provider')=='MySql':
   for receipt in rows('SELECT NativeJobId FROM realmportal.portal_receipts WHERE ActorId='+str(account_id)+' AND NativeJobId IS NOT NULL;'):jobs.add(receipt['NativeJobId'])
  else:
   journal=Path('/data/wotlk/portal/state/state.json')
   if journal.exists():
    for receipt in json.loads(journal.read_text()).get('receipts',{}).values():
     if receipt['actorId']==str(account_id) and receipt.get('nativeJobId'):jobs.add(receipt['nativeJobId'])
  actor_key=cfg.get('Native',{}).get('AuthDomainId','wotlk')+':'+str(account_id)
  actor_sql="'"+actor_key.replace("'","''")+"'"
  if cfg.get('PortalData',{}).get('Provider')=='MySql':
   rows('USE realmportal; START TRANSACTION; DELETE e FROM realmportal.portal_payment_events e JOIN realmportal.portal_payments p ON p.Id=e.PaymentId WHERE p.ActorKey='+actor_sql+'; DELETE FROM realmportal.portal_ledger WHERE ActorKey='+actor_sql+'; DELETE FROM realmportal.portal_payments WHERE ActorKey='+actor_sql+'; DELETE FROM realmportal.portal_wallets WHERE Id='+actor_sql+'; COMMIT;')
  for job in jobs:
   assert re.fullmatch(r'portal-[A-F0-9]{40}',job);soap('ff cancel --request-id '+job+' --format json')
  for char in rows('SELECT name FROM acore_characters_0.characters WHERE account='+str(account_id)+';'):
   assert re.fullmatch(r'Rpt[a-z]{9}',char['name']);soap('character erase '+char['name'])
  rows('DELETE FROM acore_playerbots_0.playerbots_account_type WHERE account_id='+str(account_id)+';')
  assert all(rows('SELECT COUNT(*) n FROM acore_characters_'+str(n)+'.characters WHERE account='+str(account_id)+';')[0]['n']=='0' for n in range(3))
  rows('START TRANSACTION; DELETE FROM acore_auth.account_access WHERE id='+str(account_id)+'; DELETE FROM acore_auth.account_banned WHERE id='+str(account_id)+'; DELETE FROM acore_auth.realmcharacters WHERE acctid='+str(account_id)+"; DELETE FROM acore_auth.account WHERE id="+str(account_id)+" AND username='"+name+"'; COMMIT;")
  removed.append(name);del owned[name]
 registry.write_text(json.dumps(owned));print(json.dumps({'removed':len(removed),'remaining':len(owned)}))
elif action=='publicfacts':
 human=rows("SELECT guid,name FROM acore_characters_0.characters c WHERE deleteDate IS NULL AND name<>'' AND account<>37 AND NOT EXISTS(SELECT 1 FROM acore_playerbots_0.playerbots_account_type b WHERE b.account_id=c.account AND b.account_type IN(1,2)) ORDER BY name,guid;")
 bot=rows("SELECT guid,name FROM acore_characters_0.characters c WHERE deleteDate IS NULL AND EXISTS(SELECT 1 FROM acore_playerbots_0.playerbots_account_type b WHERE b.account_id=c.account AND b.account_type IN(1,2)) ORDER BY guid LIMIT 1;")[0]
 print(json.dumps({'humans':human,'bot':bot}))
elif action=='restart-functions':
 subprocess.run(['docker','restart','wotlk-portal-functions'],capture_output=True,check=True,timeout=45);print(json.dumps({'restarted':True}))
elif action=='character':
 r=rows('SELECT guid,name,race,`class`,level,talentGroupsCount,activeTalentGroup FROM acore_characters_0.characters c WHERE deleteDate IS NULL AND name<>\'\' AND account<>37 AND NOT EXISTS(SELECT 1 FROM acore_playerbots_0.playerbots_account_type b WHERE b.account_id=c.account AND b.account_type IN(1,2)) ORDER BY name,guid LIMIT 1;')[0]
 r['talentSpells']=rows('SELECT spell,specMask FROM acore_characters_0.character_talent WHERE guid='+r['guid']+';')
 r['itemCount']=int(rows('SELECT COUNT(*) n FROM acore_characters_0.character_inventory WHERE guid='+r['guid']+' AND bag=0 AND slot<19;')[0]['n'])
 r['equipment']=[{'slot':int(i['slot']),'itemId':int(i['itemEntry'])} for i in rows('SELECT ci.slot,ii.itemEntry FROM acore_characters_0.character_inventory ci JOIN acore_characters_0.item_instance ii ON ii.guid=ci.item WHERE ci.guid='+r['guid']+' AND ci.bag=0 AND ci.slot<19 ORDER BY ci.slot;')]
 r['averageItemLevel']=int(rows('SELECT COALESCE(FLOOR(AVG(it.ItemLevel)),0) ilvl FROM acore_characters_0.character_inventory ci JOIN acore_characters_0.item_instance ii ON ii.guid=ci.item JOIN acore_world_0.item_template it ON it.entry=ii.itemEntry WHERE ci.guid='+r['guid']+' AND ci.bag=0 AND ci.slot<19 AND ci.slot NOT IN (3,18);')[0]['ilvl'])

 print(json.dumps(r))
else:
 name=data['name'];assert re.fullmatch(r'RP[0-9A-F]{12}',name)
 account=rows("SELECT id,username,OCTET_LENGTH(salt) saltBytes,OCTET_LENGTH(verifier) verifierBytes,expansion FROM acore_auth.account WHERE username='"+name+"';")
 assert len(account)==1
 account_id=int(account[0]['id']);assert str(account_id) not in baseline['account_identity_sha256']
 if action=='track':
  owned[name]=account_id;registry.write_text(json.dumps(owned))
 else:assert owned.get(name)==account_id
 if action=='gm':
  realm=int(data['realm']);assert realm in (-1,1,2,3)
  rows('DELETE FROM acore_auth.account_access WHERE id='+str(account_id)+';')
  if data.get('enabled',True):rows('INSERT INTO acore_auth.account_access(id,gmlevel,RealmID) VALUES('+str(account_id)+',3,'+str(realm)+');')
 elif action=='ban':
  rows('DELETE FROM acore_auth.account_banned WHERE id='+str(account_id)+';')
  if data['enabled']:rows('INSERT INTO acore_auth.account_banned(id,bandate,unbandate,bannedby,banreason,active) VALUES('+str(account_id)+",UNIX_TIMESTAMP(),UNIX_TIMESTAMP(),'portal-test','temporary native test',1);")
 elif action=='totp':
  value='NULL' if data['value']=='none' else "UNHEX('"+('3132333435363738393031323334353637383930' if data['value']=='rfc' else '')+"')"
  assert data['value'] in ('none','rfc','empty')
  rows('UPDATE acore_auth.account SET totp_secret='+value+' WHERE id='+str(account_id)+';')
 elif action=='clone':
  import secrets,string
  char_name='Rpt'+''.join(secrets.choice(string.ascii_lowercase) for _ in range(9))
  reply=soap('pdump copy Mortoize '+name+' '+char_name)
  import time
  for _ in range(20):
   char=rows("SELECT guid,name,level,at_login FROM acore_characters_0.characters WHERE account="+str(account_id)+" AND name='"+char_name+"';")
   if char:break
   time.sleep(.25)
  char=rows("SELECT guid,name,level,at_login FROM acore_characters_0.characters WHERE account="+str(account_id)+" AND name='"+char_name+"';");assert len(char)==1,reply;print(json.dumps(char[0]));raise SystemExit(0)
 elif action=='charfacts':
  guid=int(data['guid']);char=rows('SELECT guid,name,account,level,at_login,health,playerFlags,online,map,position_x,position_y,position_z FROM acore_characters_0.characters WHERE guid='+str(guid)+';');assert len(char)==1 and int(char[0]['account'])==account_id
  char[0]['corpses']=rows('SELECT COUNT(*) n FROM acore_characters_0.corpse WHERE guid='+str(guid)+';')[0]['n'];char[0]['homebind']=rows('SELECT mapId,posX,posY,posZ FROM acore_characters_0.character_homebind WHERE guid='+str(guid)+';');print(json.dumps(char[0]));raise SystemExit(0)
 elif action=='deadclone':
  guid=int(data['guid']);target=rows('SELECT account,online,name FROM acore_characters_0.characters WHERE guid='+str(guid)+';')[0];assert int(target['account'])==account_id and target['online']=='0' and re.fullmatch(r'Rpt[a-z]{9}',target['name'])
  rows('UPDATE acore_characters_0.characters SET health=0,playerFlags=playerFlags|16,at_login=at_login & ~2048 WHERE guid='+str(guid)+' AND account='+str(account_id)+' AND online=0; INSERT INTO acore_characters_0.corpse(guid,itemCache,corpseType,time) VALUES('+str(guid)+",'',1,UNIX_TIMESTAMP()) ON DUPLICATE KEY UPDATE corpseType=1;")
 elif action=='clone-online-state':
  guid=int(data['guid']);target=rows('SELECT account,name FROM acore_characters_0.characters WHERE guid='+str(guid)+';')[0]
  assert int(target['account'])==account_id and re.fullmatch(r'Rpt[a-z]{9}',target['name']) and isinstance(data['online'],bool)
  # SQL-only online flag fixture: no world login and no command execution while true.
  rows('UPDATE acore_characters_0.characters SET online='+('1' if data['online'] else '0')+' WHERE guid='+str(guid)+' AND account='+str(account_id)+';')
 elif action=='armory-detail-fixture':
  guid=int(data['guid']);target=rows('SELECT account,name,online FROM acore_characters_0.characters WHERE guid='+str(guid)+';')[0]
  assert int(target['account'])==account_id and target['online']=='0' and re.fullmatch(r'Rpt[a-z]{9}',target['name'])
  rows('UPDATE acore_characters_0.characters SET talentGroupsCount=2,activeTalentGroup=1 WHERE guid='+str(guid)+' AND account='+str(account_id)+'; UPDATE acore_characters_0.character_talent SET specMask=1 WHERE guid='+str(guid)+';')
  rows('INSERT INTO acore_characters_0.character_stats(guid,maxhealth,maxpower7,strength,agility,stamina,intellect,spirit,armor,blockPct,dodgePct,parryPct,critPct,rangedCritPct,spellCritPct,attackPower,rangedAttackPower,spellPower,resilience,resArcane) VALUES('+str(guid)+',10000,1000,321,123,456,77,99,4567,12.5,13.25,8.75,22.5,17.5,11.5,2000,1500,700,400,55) ON DUPLICATE KEY UPDATE maxhealth=10000,maxpower7=1000,strength=321,spirit=99,armor=4567,critPct=22.5;')
  rows('INSERT INTO acore_characters_0.character_skills(guid,skill,value,`max`) VALUES('+str(guid)+',164,300,450) ON DUPLICATE KEY UPDATE value=300,`max`=450; INSERT INTO acore_characters_0.character_spell(guid,spell,specMask) VALUES('+str(guid)+',2663,3) ON DUPLICATE KEY UPDATE specMask=3; INSERT INTO acore_characters_0.character_achievement(guid,achievement,date) VALUES('+str(guid)+',6,1700000000) ON DUPLICATE KEY UPDATE date=1700000000;')
  print(json.dumps({'fixture':True,'stats':{'Health':'10000','Strength':'321','Spirit':'99','Armor':'4567','Critical Strike':'22.5%','Runic Power':'100'},'achievement':6,'recipe':2663,'groups':2,'activeGroup':1}));raise SystemExit(0)
 elif action=='armoryfacts':
  guid=int(data['guid']);assert rows('SELECT account FROM acore_characters_0.characters WHERE guid='+str(guid)+';')[0]['account']==str(account_id)
  print(json.dumps({'talents':rows('SELECT spell,specMask FROM acore_characters_0.character_talent WHERE guid='+str(guid)+';'),'skills':rows('SELECT skill,value,`max` FROM acore_characters_0.character_skills WHERE guid='+str(guid)+';'),'achievements':rows('SELECT achievement,date FROM acore_characters_0.character_achievement WHERE guid='+str(guid)+';')}));raise SystemExit(0)
 elif action=='removehome':
  guid=int(data['guid']);assert rows('SELECT account FROM acore_characters_0.characters WHERE guid='+str(guid)+';')[0]['account']==str(account_id)
  rows('DELETE FROM acore_characters_0.character_homebind WHERE guid='+str(guid)+';')
  print(json.dumps(rows("SELECT map,position_x,position_y,position_z FROM acore_world_0.game_tele WHERE name='Stormwind';")[0]));raise SystemExit(0)
 elif action=='bot':
  rows('DELETE FROM acore_playerbots_0.playerbots_account_type WHERE account_id='+str(account_id)+';')
  if data.get('enabled',True):rows('INSERT INTO acore_playerbots_0.playerbots_account_type(account_id,account_type) VALUES('+str(account_id)+',1);')
 elif action=='gameproof':
  exec(base64.b64decode('PROBE_SOURCE'),globals())
  print(json.dumps(game_auth_probe(name,data['password'])));raise SystemExit(0)
 elif action not in ('track','facts'):raise ValueError('Unknown operator action')
 facts=account[0]
 facts['gmRows']=int(rows('SELECT COUNT(*) n FROM acore_auth.account_access WHERE id='+str(account_id)+';')[0]['n'])
 facts['realmRows']=int(rows('SELECT COUNT(*) n FROM acore_auth.realmcharacters WHERE acctid='+str(account_id)+';')[0]['n'])
 print(json.dumps(facts))
'''.replace('PAYLOAD', payload).replace('MYSQL_SOURCE', common.MYSQL).replace('PROBE_SOURCE',probe)
print(common.remote(remote, timeout=60))

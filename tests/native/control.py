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
import base64,json,re,subprocess,urllib.request,urllib.error
from pathlib import Path
data=json.loads(base64.b64decode('PAYLOAD'))
stage=Path('/root/wotlk/local/deployments/realmportal-foundations-20261214')
baseline=json.loads((stage/'before.json').read_text())
registry=stage/'native-test-accounts.json'
owned=json.loads(registry.read_text()) if registry.exists() else {}
MYSQL=MYSQL_SOURCE
def rows(query):
 r=subprocess.run(MYSQL,input=query,text=True,capture_output=True,timeout=30)
 if r.returncode:raise RuntimeError('Operator SQL failed; inspect private server diagnostics')
 lines=r.stdout.splitlines()
 return [dict(zip(lines[0].split('\t'),line.split('\t'))) for line in lines[1:]] if lines else []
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
  with urllib.request.urlopen(request,timeout=25) as response:result={'status':response.status,'body':json.load(response)}
 except urllib.error.HTTPError as error:result={'status':error.code,'body':json.load(error)}
 print(json.dumps(result))
elif action=='cleanup':
 removed=[]
 for name,account_id in list(owned.items()):
  assert re.fullmatch(r'RP[0-9A-F]{12}',name) and str(account_id) not in baseline['account_identity_sha256']
  assert all(rows('SELECT COUNT(*) n FROM acore_characters_'+str(n)+'.characters WHERE account='+str(account_id)+';')[0]['n']=='0' for n in range(3))
  rows('START TRANSACTION; DELETE FROM acore_auth.account_access WHERE id='+str(account_id)+'; DELETE FROM acore_auth.account_banned WHERE id='+str(account_id)+'; DELETE FROM acore_auth.realmcharacters WHERE acctid='+str(account_id)+"; DELETE FROM acore_auth.account WHERE id="+str(account_id)+" AND username='"+name+"'; COMMIT;")
  removed.append(name);del owned[name]
 registry.write_text(json.dumps(owned));print(json.dumps({'removed':len(removed),'remaining':len(owned)}))
elif action=='character':
 r=rows('SELECT guid,name,race,`class`,level FROM acore_characters_0.characters WHERE deleteDate IS NULL AND name<>\'\' ORDER BY name,guid LIMIT 1;')[0]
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

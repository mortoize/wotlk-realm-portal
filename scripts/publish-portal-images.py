#!/usr/bin/env python3
"""Build and publish only the two portal images using existing Docker registry credentials."""
import argparse,json,subprocess,re,os
from pathlib import Path

root=Path(__file__).resolve().parents[1]
def run(args):return subprocess.check_output(args,cwd=root,text=True).strip()
def manifest_config(image):
 value=json.loads(run(['docker','buildx','imagetools','inspect','--raw',image]))
 if 'manifests' in value:
  target=next(m for m in value['manifests'] if m.get('platform',{}).get('os')=='linux' and m.get('platform',{}).get('architecture')=='amd64')
  value=json.loads(run(['docker','buildx','imagetools','inspect','--raw',image.rsplit(':',1)[0]+'@'+target['digest']]))
 return value.get('config',{}).get('digest')
def main():
 parser=argparse.ArgumentParser();parser.add_argument('--registry',default='proget.ovinet.hu/eu-ronique-docker/acore');parser.add_argument('--tag');parser.add_argument('--latest',action='store_true');args=parser.parse_args()
 git=os.environ.get('PORTAL_GIT','git')
 if run([git,'status','--porcelain']):raise SystemExit('Commit and verify the candidate before publishing images.')
 revision=run([git,'rev-parse','HEAD']);tag=args.tag or 'foundations-'+revision[:12]
 version=(root/'VERSION').read_text(encoding='utf-8').strip()
 if not re.fullmatch(r'\d+\.\d+\.\d+(?:-[A-Za-z0-9.]+)?',version):raise SystemExit('Invalid product version')
 if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,127}',tag):raise SystemExit('Invalid image tag')
 receipt={'source_commit':revision,'version':version,'tag':tag,'registry':args.registry,'images':{}}
 for role,dockerfile in [('functions','Functions.Dockerfile'),('web','Web.Dockerfile')]:
  image=args.registry+'/ac-wotlk-portal-'+role+':'+tag
  subprocess.run(['docker','build','--platform','linux/amd64','--build-arg','SOURCE_REVISION='+revision,'--build-arg','PRODUCT_VERSION='+version,'-f','docker/'+dockerfile,'-t',image,'.'],cwd=root,check=True)
  image_id=run(['docker','image','inspect',image,'--format','{{.Id}}'])
  probe=subprocess.run(['docker','buildx','imagetools','inspect','--raw',image],text=True,capture_output=True,timeout=60)
  if probe.returncode==0:
   if manifest_config(image)!=image_id:raise SystemExit('Refusing to overwrite immutable image '+image)
  elif any(term in probe.stderr.lower() for term in ['not found','manifest unknown','does not exist']):subprocess.run(['docker','push',image],cwd=root,check=True)
  else:raise SystemExit('Registry lookup failed for immutable image '+image)
  inspect=json.loads(run(['docker','buildx','imagetools','inspect',image,'--format','{{json .Manifest}}']))
  digest=inspect['digest']
  if manifest_config(image)!=image_id:raise SystemExit('Published config digest mismatch')
  receipt['images'][role]={'image':image,'image_id':image_id,'digest':digest,'immutable':image.rsplit(':',1)[0]+'@'+digest,'rolling':image.rsplit(':',1)[0]+':latest'}
 if args.latest:
  for item in receipt['images'].values():subprocess.run(['docker','tag',item['image'],item['rolling']],check=True);subprocess.run(['docker','push',item['rolling']],check=True)
 path=root/'artifacts/portal.images.lock.json';path.parent.mkdir(exist_ok=True);path.write_text(json.dumps(receipt,indent=2)+'\n');print('Publication receipt:',path)
if __name__=='__main__':main()

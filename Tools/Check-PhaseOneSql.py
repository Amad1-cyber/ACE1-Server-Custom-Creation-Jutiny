from pathlib import Path
import subprocess, os
mysql=r'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe'
env=os.environ.copy()
if not env.get('MYSQL_PWD'): raise RuntimeError('Set MYSQL_PWD for the local MySQL root account before running checks.')
def run(sql):
 p=subprocess.run([mysql,'-u','root','--batch','--skip-column-names'],input=sql,text=True,capture_output=True,env=env)
 if p.returncode: raise RuntimeError(p.stderr)
 return p.stdout
procs=Path('Build/jutiny_vogus.sql').read_text().split('-- ---------------------------------------------------------------- Vogus banderlings')[0]
content=Path('Build/jutiny_phase1_content.sql').read_text()
positions=Path('Build/jutiny_phase1_positions.sql').read_text()
combined=procs+content+'\n'+positions
if Path('Build/jutiny_miutus_positions.sql').exists():
 combined+='\n'+procs+Path('Build/jutiny_miutus_content.sql').read_text()+'\n'+Path('Build/jutiny_miutus_positions.sql').read_text()
Path('Build/jutiny_phase1.sql').write_text(combined)
tables=run('SHOW TABLES IN ace_world;').splitlines()
selected=[t for t in tables if t=='weenie' or t.startswith('weenie_properties_') or t in ('quest','landblock_instance')]
run('CREATE DATABASE IF NOT EXISTS jutiny_phase1_check;\n'+'\n'.join(f'CREATE TABLE IF NOT EXISTS jutiny_phase1_check.`{t}` LIKE ace_world.`{t}`;' for t in selected))
ids='7,36,39,45,56,60,65,86,109,115,165,252,260,12097,24937,999110,999451,999501,999502,999503'
for t in selected:
 if t=='weenie': where=f'class_Id IN ({ids})'
 elif t.startswith('weenie_properties_') and t!='weenie_properties_emote_action': where=f'object_Id IN ({ids})'
 else: continue
 run(f'REPLACE INTO jutiny_phase1_check.`{t}` SELECT * FROM ace_world.`{t}` WHERE {where};')
print(run(combined.replace('ace_world','jutiny_phase1_check')))
print(run('SELECT class_Id,class_Name,type FROM jutiny_phase1_check.weenie WHERE class_Id IN(999130,999131,999420,999452,999710); SELECT COUNT(*) AS placed_objects FROM jutiny_phase1_check.landblock_instance; SELECT COUNT(*) AS drudge_profiles FROM jutiny_phase1_check.weenie_properties_generator WHERE object_Id=999452;'))
# Re-run proves deployment is idempotent, including dialogue action ordering.
run(combined.replace('ace_world','jutiny_phase1_check'))
print('PASS: SQL migration applied twice in an isolated database')
import json
actions=json.loads(run("SELECT JSON_ARRAYAGG(JSON_OBJECT('category',e.category,'quest',COALESCE(e.quest,''),'order',a.`order`,'type',a.type,'message',a.message,'amount',a.amount,'xp',a.amount_64,'min',a.min,'max',a.max)) FROM jutiny_phase1_check.weenie_properties_emote e JOIN jutiny_phase1_check.weenie_properties_emote_action a ON a.emote_Id=e.id WHERE e.object_Id=999130;"))
flags={}
xp=0
def dialogue(category=7,quest=''):
 global xp
 for a in sorted((a for a in actions if a['category']==category and a['quest']==quest),key=lambda a:a['order']):
  t,m=a['type'],a['message']
  if t==21: dialogue(12 if flags.get(m,0)>0 else 13,m)
  elif t==30: dialogue(12 if a['min']<=flags.get(m,0)<=a['max'] else 13,m)
  elif t==22: flags[m]=flags.get(m,0)+1
  elif t==70: flags[m]=a['amount']
  elif t==2: xp+=a['xp']
dialogue()
assert flags.get('JutinyMintuStarted')==1 and flags.get('JutinyBoguKills')==0 and xp==0
flags['JutinyBoguKills']=9
dialogue()
assert xp==0 and not flags.get('JutinyMintuDone')
flags['JutinyBoguKills']=10
dialogue()
assert xp==10000 and flags.get('JutinyMintuDone')==1
dialogue()
assert xp==10000 and flags.get('JutinyMintuDone')==1
print('PASS: Mintu dialogue starts quest, rejects 9 kills, rewards 10 kills once, and rejects repeat rewards')

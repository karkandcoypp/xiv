"""Reproducible catalog: saved wiki stage tables + installed English Lumina Item sheet.
No numeric item IDs are invented. Missing/ambiguous names fail the build.
"""
import json, pathlib
p = pathlib.Path(__file__).resolve().parents[1]
items = json.loads((p/'data/extracted.json').read_text(encoding='utf-8-sig'))
by = {}
for i in items: by.setdefault(i['Name'], []).append(i)
used = {}
def item(name):
    matches = by.get(name, [])
    assert len(matches) == 1, (name, matches)
    i = matches[0]; used[i['Id']] = i
    return i
jobs = dict(zip([20,21,22,23,24,25,26,28,29,92,96,98,99,111,112,149,150,180,181,196,197],
                ['PLD','MNK','WAR','DRG','BRD','WHM','BLM','SMN','SCH','NIN','MCH','DRK','AST','SAM','RDM','GNB','DNC','RPR','SGE','VPR','PCT']))
c = dict(Schema=1, Version='2026-12-06.2', GameVersion='2026.11.25.0000.0000', Items=[], Weapons=[], Quests=[], Duties=[], Requirements=[], Routes=[], Activities=[])
for series, count in [('Zodiac',8),('Eureka',16),('Resistance',6),('Manderville',4),('Phantom',5)]:
    tables=json.loads((p/f'research/{series.lower()}-tables.json').read_text(encoding='utf-8'))
    if series=='Eureka':
        matrix=tables[-1]['Items']
        stages=[]
        for level,suffix in [(290,''),(335,''),(335,' +1'),(335,' +2'),(355,''),(360,''),(360,' +1'),(370,''),(370,' +1'),(370,' +2'),(385,''),(390,''),(390,' +1'),(400,''),(405,'Eureka'),(405,'Physeos')]:
            base=[i for i in matrix if i['Level']==level and (suffix not in ['Eureka','Physeos'] or i['Name'].endswith(suffix))]
            stage=[item(i['Name']+suffix) if suffix.startswith(' +') else item(i['Name']) for i in base]
            assert len(stage)==16, (level,suffix,len(stage))
            stages.append(stage)
    else:
        stages=[t['Items'] for t in tables[:count]]
        if series=='Zodiac': stages[1]=[i for i in stages[1] if i['Level']==90]
    for category in sorted(set(i['Job'] for i in stages[0])):
        ss=[]
        for n,stage in enumerate(stages,1):
            originals=[item(i['Name']) for i in stage if i['Job']==category]
            assert len(originals)==(2 if category==20 else 1), (series,n,category)
            ss.append(dict(Number=n, Items=[i['Id'] for i in originals], Replicas=[]))
        final=' + '.join(i['Name'] for i in stages[-1] if i['Job']==category)
        c['Weapons'].append(dict(Job=jobs[category], Name=final, Stages=ss, Series=series))
def need(series,stage,name,n,once='',job='',hq=False):
    c['Requirements'].append(dict(Series=series,Stage=stage,Item=item(name)['Id'],Quantity=n,Once=once,Job=job,HqOnly=hq))
def buy(name,currency,price,vendor,unlock):
    key=name+':'+currency
    if any(s['Key']==key for s in c['Routes']): return
    c['Routes'].append(dict(Key=key,Item=item(name)['Id'],Yield=1,Currency=currency,Price=price,Ingredients=[],Vendor=vendor,Unlock=unlock))
def farm(name,source,unlock='Quest access'):
    buy(name,'Farm',0,source,unlock)
def activity(series,stage,key,name,n,source,currency='',price=0,once=''):
    c['Activities'].append(dict(Key=key,Series=series,Stage=stage,Name=name,Quantity=n,Source=source,Currency=currency,Price=price,Once=once))
for stage,name in enumerate(['Manderium Meteorite','Complementary Chondrite','Amplifying Achondrite','Cosmic Crystallite'],1):
    need('Manderville',stage,name,3);buy(name,'Poetics',500,'Jubrunnah — Radz-at-Han (12.2, 10.9)','Manderville stage '+str(stage))
need('Resistance',1,'Thavnairian Scalepowder',4);buy('Thavnairian Scalepowder','Poetics',250,'Auriana / Hismena — Special Arms','Resistance unlocked')
for stage,names,n,source,once in [(2,['Tortured','Sorrowful','Harrowing'],20,'HW FATEs / Bozjan Southern Front',''),(3,['Bitter'],6,'Level 60 dungeons / leveling roulette / Bozja',''),(4,['Loathsome'],15,'Castrum Lacus Litore / critical engagements / Crystal Tower',''),(5,['Haunting','Vexatious'],18,'HW / SB alliance raids or FATEs','The Resistance Remembers'),(6,['Bleak','Lurid'],30,'Zadnor / Eden raids','A Fond Memory')]:
    for prefix in names:
        name=prefix+' Memory of the Dying';need('Resistance',stage,name,n,once);farm(name,source)
for stage,name,n,source,once in [(5,'Timeworn Artifact',15,'Delubrum Reginae / Palace of the Dead',''),(6,'Raw Emotion',15,'Level 70 dungeons / Dalriada / Delubrum Reginae',''),(6,'Compact Axle',30,'Zadnor / Alexander raids','Spare Parts'),(6,'Compact Spring',30,'Zadnor / Alexander raids','Spare Parts'),(6,'A Day in the Life: Battles for the Realm',30,'Zadnor / Omega raids','Tell Me a Story'),(6,'A Day in the Life: Beyond the Rift',30,'Zadnor / Omega raids','Tell Me a Story')]:
    need('Resistance',stage,name,n,once);farm(name,source)
activity('Resistance',4,'bozja-story','Bozja rank 10, Castrum and Delubrum story access',1,'Complete the Save the Queen story',once='Bozja story')
activity('Eureka',1,'antiquated','Acquire Antiquated weapon (both PLD components)',1,'Level 70 job quest; Calamity Salvager only after unlock')
for stage,name,n in [(2,'Protean Crystal',100),(3,'Protean Crystal',400),(4,'Protean Crystal',800),(5,"Pazuzu's Feather",3),(6,'Frosted Protean Crystal',5),(7,'Frosted Protean Crystal',10),(7,'Pagos Crystal',500),(8,'Frosted Protean Crystal',16),(8,"Louhi's Ice",5),(9,'Pyros Crystal',150),(10,'Pyros Crystal',200),(11,'Pyros Crystal',300),(11,"Penthesilea's Flame",5),(12,'Hydatos Crystal',50),(13,'Hydatos Crystal',100),(14,'Hydatos Crystal',100),(15,'Hydatos Crystal',100),(15,'Crystalline Scale',5),(16,'Eureka Fragment',100)]:
    need('Eureka',stage,name,n);farm(name,'Eureka field operations; Fragment: Baldesion Arsenal; Frosted: Pagos light kettle')
for name,base,n in [("Pazuzu's Feather",'Protean Crystal',300),("Louhi's Ice",'Pagos Crystal',50),("Penthesilea's Flame",'Pyros Crystal',50)]:
    c['Routes'].append(dict(Key=name+':exchange',Item=item(name)['Id'],Yield=1,Currency='',Price=0,Ingredients=[dict(Item=item(base)['Id'],Quantity=n)],Vendor='Expedition Birdwatcher — corresponding Eureka zone',Unlock='Eureka Birdwatcher'))
for stage,n in [(9,10),(10,20),(11,30)]:
    activity('Eureka',stage,'logos'+str(n),'Unlock '+str(n)+' unique Logos actions',1,'Logos Manipulator; cumulative unlock, confirm each threshold',once='Logos '+str(n))
need('Zodiac',1,'Radz-at-Han Quenching Oil',1);buy('Radz-at-Han Quenching Oil','Poetics',15,'Auriana — Mor Dhona','Zodiac vendor')
need('Zodiac',2,'Thavnairian Mist',3)
for i in items:
    if i['Name'].startswith('Atma of the '): need('Zodiac',3,i['Name'],1);farm(i['Name'],'ARR FATEs in the corresponding Atma zone, Zenith weapon equipped')
for job,weapon,materia in [('PLD','Aeolian Scimitar','Battledance'),('WAR',"Barbarian's Bardiche",'Battledance'),('DRG',"Champion's Lance",'Savage Aim'),('MNK',"Wildling's Cesti",'Savage Aim'),('NIN',"Vamper's Knives","Heavens' Eye"),('BRD',"Longarm's Composite Bow","Heavens' Eye"),('BLM','Sanguine Scepter','Savage Might'),('SMN',"Erudite's Picatrix of Casting",'Savage Might'),('WHM',"Madman's Whispering Rod",'Quicktongue'),('SCH',"Erudite's Picatrix of Healing",'Quicktongue')]:
    need('Zodiac',1,weapon,1,job=job);farm(weapon,'Craft / Market Board; meld the two specified grade III materia')
    name=materia+' Materia III';need('Zodiac',1,name,2,job=job);farm(name,'Market Board / materia acquisition; no assumed gil price')
activity('Zodiac',1,'reborn','A Relic Reborn combat and meld objectives',1,'Gerolt: Chimera, Amdapor Keep, beastmen, Hydra, Ifrit/Garuda/Titan Hard; quest order')
activity('Zodiac',4,'books','Animus books purchased and completed',9,'G\'jusana — Mor Dhona. Buy/finish one book at a time; each has its own objectives. Enter completed count.','Poetics',100)
need('Zodiac',5,'Superior Enchanted Ink',3);need('Zodiac',5,'Alexandrite',75);farm('Alexandrite','Mysterious Map / FATEs / Allied Seals; map purchases are sequential (unique map), 5 Alexandrite per map')
buy('Mysterious Map','Poetics',75,'Auriana — Mor Dhona; ONE map at a time. This is the total sequential budget, not an immediate bulk purchase.','Alexandrite maps')
c['Routes'][-1]['Sequential']=True
c['Routes'].append(dict(Key='Alexandrite:map',Item=item('Alexandrite')['Id'],Yield=5,Currency='',Price=0,Ingredients=[dict(Item=item('Mysterious Map')['Id'],Quantity=1)],Vendor='Decipher, Dig, defeat enemies, open chest; repeat one map at a time. Planned output, not owned inventory.',Unlock='Alexandrite maps',Sequential=True))
activity('Zodiac',5,'infusions','Successful Sphere Scroll infusions',75,'Choose your stats and materia grades manually; failures consume materia. No invented fixed materia cost.')
activity('Zodiac',6,'nexus','Nexus soul attunement',1,'Complete light attunement with Novus equipped; inspect Zodiac Glass')
for name,n,currency,price,vendor in [('Bombard Core',4,'GC',20000,'GC Quartermaster — Second Lieutenant'),('Sacred Spring Water',4,'Poetics',200,'Auriana — Wherefore Art Thou, Zodiac'),('Furite Sand',1,'Gil',100000,'Merchant & Mender — Whitebrim Front'),('Allagan Resin',1,'Gil',100000,'Merchant & Mender — Forgotten Springs'),('Bronze Lake Crystal',1,'Gil',100000,"Junkmonger — Jijiroon's Trading Post"),('Brass Kettle',1,'Gil',100000,'Tool Supplier & Mender — Hyrstmill')]:
    need('Zodiac',7,name,n);buy(name,currency,price,vendor,'Zodiac Braves vendors')
for name in ['Perfect Firewood','Furnace Ring','Perfect Pestle','Perfect Mortar','Perfect Vellum','Perfect Pounce','Perfect Cloth','Tailor-made Eel Pie']:
    need('Zodiac',7,name,1,hq=True);farm(name,'HQ required: craft / Market Board; NQ does not count')
for quest,duties in [('A Ponze of Flesh',"Dzemael Darkhold; Brayflox's Longstop (Hard); Halatali (Hard); Snowcloak"),('Labor of Love',"Aurum Vale; Haukke Manor (Hard); Lost City of Amdapor; Sastasha (Hard)"),('Method in His Malice',"Wanderer's Palace; Copperbell Mines (Hard); Hullbreaker Isle; Sunken Temple of Qarn (Hard)"),('A Treasured Mother',"Amdapor Keep; Pharos Sirius; Tam-Tara Deepcroft (Hard); Stone Vigil (Hard)")]:
    activity('Zodiac',7,quest,quest+' — dungeon quest drops',1,duties+'; follow ordered quest turn-ins. Key-item progress is manual.')
activity('Zodiac',8,'mahatma','Mahatmas acquired and awakened',12,'Remon — Swiftperch. Buy and awaken one at a time; enter completed count.','Poetics',50)
for stage,name in enumerate(['Arcanite','Waxing Arcanite','Waning Arcanite','Ecliptic Arcanite'],1):
    need('Phantom',stage,name,3);buy(name,'Mathematics',500,'Ermina — Phantom Village (6.9, 7.3)','Phantom stage '+str(stage))
for prefix in ['Azurite','Verdigris','Malachite','Realgar','Caput Mortuum','Orpiment']:
    name=prefix+' Demiatma';need('Phantom',1,name,3,'Arcane Artistry');farm(name,'Occult Crescent FATEs with quest active')
for stage,once,name,currency,price,source in [(2,'Keeping the Old Ways Alive','Rroneek Glue','Gil',300000,'Goplu — Tuliyollal'),(2,'Keeping the Old Ways Alive',"Ut'ohmu Siderite",'Bicolor Gemstones',600,"Rral Wuruq — Yak T'el"),(3,'Timeworn Techniques','Umbral Clay','Gil',500000,'Goplu — Tuliyollal'),(4,'Under No Illusion','Monarch Whetstone','Gil',500000,'Goplu — Tuliyollal')]:
    need('Phantom',stage,name,1,once);buy(name,currency,price,source,once)
for stage,once,names in [(2,'Keeping the Old Ways Alive',['Synthetic Dark Matter Alpha','Synthetic Dark Matter Beta','Synthetic Dark Matter Gamma']),(3,'Timeworn Techniques',['Aspected Aetheroconductor','Aspected Aether Agglomerate','Aspected Aetherocatalyst']),(4,'Under No Illusion',['Ancestral Alloy Ingot','Ascendant Twine','Majestic Polish'])]:
    for name in names: need('Phantom',stage,name,1,once);farm(name,'Craft / Market Board; no assumed gil price')
for color,source in [('Green','High-level dungeons'),('Blue','Alliance raids'),('Red','Trials'),('Yellow','Normal raids')]:
    activity('Phantom',2,'aether'+color,color+' aether',10000,'Duty Roulette: '+source+'; check the quest gauge; bonuses vary',once='Aether, Aether, Everywhere')
need('Phantom',3,'Crystal Paste',1200,'In Pursuit of Perfection');farm('Crystal Paste','Quest activities / Occult Crescent; ordered turn-ins 100, 200, 300, 600')
for suffix in ['α','β','γ']:
    name='Phantom Dispeller '+suffix;need('Phantom',4,name,100,'Phantoms to Fillet');farm(name,'Quest activities / Occult Crescent')
for key,n,source in [('Yok Tural',1,"Specified enemies and 5 gold FATEs in EACH of Urqopacha, Kozama'uka, Yak T'el"),('Xak Tural',1,'Specified enemies and 5 gold FATEs in EACH of Shaaloani and Heritage Found'),('Unlost World',1,'Specified enemies and 5 gold FATEs in Living Memory'),('Leveling dungeons',5,'Each Dawntrail level 91–99 dungeon once'),('Expert dungeons',8,'Each of the eight level 100 dungeons once'),('Trials',7,'Each Dawntrail normal trial once, excluding The Windward Wilds'),('Alliance raids',3,"Each Echoes of Vana'diel alliance raid once"),('The Arcadion',12,'Each Arcadion normal raid once')]:
    activity('Phantom',5,'final-'+key,'Final Phantasm: '+key,n,source+'; confirm individual objectives in the Knowledge Crystal',once='Final Phantasm')
# Mathematics row is a real Item sheet currency, used by the game adapter.
item('Allagan Tomestone of Mathematics')
c['Items']=sorted(used.values(),key=lambda i:i['Id'])
(p/'data/expansions.json').write_text(json.dumps(c,ensure_ascii=False,indent=2),encoding='utf-8')
print('Expansion catalog:',len(c['Weapons']),'weapons',len(c['Items']),'verified items',len(c['Requirements']),'requirements',len(c['Activities']),'activities')

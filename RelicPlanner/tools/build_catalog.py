import json,pathlib
p=pathlib.Path('RelicPlanner'); all=json.loads((p/'data/extracted.json').read_text(encoding='utf-8-sig')); by={x['Name']:x for x in all}
def item(n):
 assert n in by,n
 return by[n]['Id']
materials=['Unidentifiable Bone','Unidentifiable Shell','Unidentifiable Ore','Unidentifiable Seeds','Adamantite Francesca','Titanium Alloy Mirror','Dispelling Arrow','Kingcake','Aether Oil','Umbrite','Crystal Sand','Singing Cluster','Pneumite','Archaic Enchanted Ink','Superior Enchanted Ink','Thavnairian Mist','Enchanted Rubber','Fast-drying Carboncoat','Divine Water','Fast-acting Allagan Catalyst','Astral Nodule','Umbral Nodule','Newborn Soulstone','Moonstone',"Blue Crafters' Scrip Token","Blue Gatherers' Scrip Token"]+['Luminous '+x+' Crystal' for x in ['Ice','Wind','Fire','Earth','Lightning','Water']]+['Allagan Tomestone of Poetics','Gil','Storm Seal','Serpent Seal','Flame Seal']
# Currency names are resolved exactly from installed English sheets.
for n in materials:
 if n not in by: print('MISSING',n)
jobs=['PLD','MNK','WAR','DRG','BRD','NIN','DRK','MCH','WHM','BLM','SMN','SCH','AST']
base=['Hauteclaire','Rising Suns','Parashu','Brionac','Berimbau','Yukimitsu','Deathbringer','Ferdinand','Seraph Cane','Lunaris Rod','Almandal','Elements','Atlas','Prytwen']
anima=['Almace','Verethragna','Ukonvasara','Rhongomiant','Gandiva','Kannagi','Nothung','Armageddon','Majestas','Hvergelmir','Draconomicon','Tetrabiblos','Deneb','Ancile']
recond=['Sword of the Twin Thegns',"Sultan's Fists",'Axe of the Blood Emperor','Trident of the Overlord','Bow of the Autarch','Spurs of the Thorn Prince','Guillotine of the Tyrant','Flame of the Dynast','Cane of the White Tsar','Rod of the Black Khan','Book of the Mad Queen','Word of the Magnate','Sphere of the Last Heir','Shield of the Twin Thegns']
final=['Aettir','Nyepels','Minos','Areadbhar','Terpander','Sandungs','Cronus','Deathlocke','Sindri','Kaladanda','Mimesis','Anabasis','Canopus','Priwen']
weapons=[]; used=set(n for n in materials if n in by)
for i,j in enumerate(jobs):
 stages=[]
 for st in range(8):
  names=[]
  for k in ([i,13] if j=='PLD' else [i]):
   names.append(['Animated '+base[k],base[k]+' Awoken',anima[k],'Hyperconductive '+anima[k],recond[k],'Sharpened '+recond[k],final[k],final[k]+' Lux'][st])
  used.update(names)
  replicas=[]
  for n in names:
   for candidate in ['Replica '+n,n+' Replica']:
    if candidate in by: replicas.append(item(candidate));used.add(candidate)
  stages.append({'Number':st+1,'Items':[item(n) for n in names],'Replicas':replicas})
 weapons.append({'Job':j,'Name':final[i]+' Lux'+(' + Priwen Lux' if j=='PLD' else ''),'Stages':stages})
qnames=['Soul without Life','Toughening Up','Coming into Its Own','Finding Your Voice','A Dream Fulfilled','Future Proof','Born Again Anima','Best Friends Forever','An Unexpected Proposal','Body and Soul','Words of Wisdom','Some Assembly Required']
qs=json.loads((p/'data/extracted.json.quests').read_text()); quests=[x for x in qs if x['Name'].lstrip('\ue0bf ').lower() in [n.lower() for n in qnames]]
dnames=['Snowcloak','Sastasha (Hard)','The Sunken Temple of Qarn (Hard)','The Keeper of the Lake',"The Wanderer's Palace (Hard)",'Amdapor Keep (Hard)','The Dusk Vigil','Sohm Al','The Aery','The Vault','The Lost City of Amdapor (Hard)','The Great Gubal Library (Hard)','Sohm Al (Hard)','The Bowl of Embers (Hard)','The Howling Eye (Hard)','The Navel (Hard)','Thornmarch (Hard)','The Whorleater (Hard)','The Striking Tree (Hard)','The Akh Afah Amphitheatre (Hard)','Thok ast Thok (Hard)','The Limitless Blue (Hard)','Containment Bay S1T7','Containment Bay P1T6','Containment Bay Z1T9']
ds=json.loads((p/'data/extracted.json.duties').read_text()); duties=[]
for i,n in enumerate(dnames):
 hits=[x for x in ds if x['Name'].lower()==n.lower()];assert len(hits)==1,(n,hits)
 duties.append(dict(hits[0],Stage=2 if i<10 else 7 if i<13 else 8,Order=i))
cat={'Schema':1,'Version':'2026.12.06.1','GameVersion':'2026.11.25.0000.0000','Items':[by[n] for n in sorted(used)],'Weapons':weapons,'Quests':quests,'Duties':duties,'Sources':['https://ffxiv.consolegameswiki.com/wiki/Anima_Weapons/Quest','https://ffxiv.consolegameswiki.com/wiki/Reconditioned_Anima_Weapons/Quest','https://ffxiv.consolegameswiki.com/wiki/Complete_Anima_Weapons/Quest']}
(p/'data/anima.json').write_text(json.dumps(cat,ensure_ascii=False,indent=2),encoding='utf-8')
print('Catalog',len(used),'items;',len(quests),'quests;',len(duties),'duties; replicas',sum(len(s['Replicas']) for w in weapons for s in w['Stages']))


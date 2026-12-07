import sys,json,pathlib
sys.path.insert(0,'.python-deps')
from bs4 import BeautifulSoup
p=pathlib.Path('RelicPlanner');items=json.loads((p/'data/extracted.json').read_text(encoding='utf-8-sig'));by={x['Name'].casefold():x for x in items}
for series in ['manderville','resistance','eureka','zodiac','phantom']:
 soup=BeautifulSoup((p/f'research/{series}.html').read_text(encoding='utf-8-sig'),'html.parser');main=max(soup.select('.mw-parser-output'),key=lambda x:len(x.get_text()));parts=[];heading=''
 for child in main.find_all(['h2','h3','table']):
  if child.name in ['h2','h3']: heading=child.get_text(' ',strip=True)
  if child.name=='table':
   candidates={}
   for a in child.select('a'):
    n=a.get('title','').casefold();i=by.get(n) or by.get(a.get_text(strip=True).casefold())
    if i and i['Job'] in [20,21,22,23,24,25,26,28,29,92,96,98,99,111,112,149,150,180,181,196,197] and i['Level']>=80 and not i['Name'].startswith('Replica'):candidates[i['Id']]=i
   if candidates: parts.append({'Heading':heading,'Items':list(candidates.values())})
 (p/f'research/{series}-tables.json').write_text(json.dumps(parts,ensure_ascii=False,indent=2),encoding='utf-8')
 # Inspect factual requirement text without full tables.
 for table in main.find_all('table'): table.decompose()
 (p/f'research/{series}-text.txt').write_text(main.get_text('\n',strip=True),encoding='utf-8')
 print(series,[(x['Heading'],len(x['Items']),sorted(set(i['Level'] for i in x['Items']))) for x in parts])


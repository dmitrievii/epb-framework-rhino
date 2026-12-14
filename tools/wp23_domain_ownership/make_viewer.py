#!/usr/bin/env python3
"""Self-contained offline ownership/dependency explorer (SVG + local JS only)."""
from pathlib import Path
import argparse,json,html
p=argparse.ArgumentParser();p.add_argument('--out',required=True);a=p.parse_args();out=Path(a.out)
graph=json.loads((out/'WP23_R2_DOMAIN_GRAPH.json').read_text());domains=graph['domains'];ops=graph['operations'];edges=graph['domain_edges']
# 12 domains in 3 columns, 4 rows. Orthogonal layout and source evidence on selection.
W,H=1120,780;xs=[185,560,935];ys=[112,292,472,652];coords={d['id']:(xs[i%3],ys[i//3]) for i,d in enumerate(domains)}
s=[]
for e in edges:
 a,b=e['from_domain'],e['to_domain'];x1,y1=coords[a];x2,y2=coords[b]
 if a==b:continue
 s.append(f'<path class="edge" data-from="{a}" data-to="{b}" d="M{x1},{y1} Q{(x1+x2)/2},{(y1+y2)/2-24} {x2},{y2}" stroke="#9baab8" stroke-width="{min(6,1.2+e["edge_count"]*.4):.1f}" fill="none" opacity=".45"><title>{a} → {b}: {e["edge_count"]}</title></path>')
for d in domains:
 x,y=coords[d['id']];title=html.escape(d['title'])[:33];s.append(f'<g class="node" data-id="{d["id"]}" tabindex="0" role="button" aria-label="{title}"><rect x="{x-155}" y="{y-39}" width="310" height="78" rx="12" fill="#edf4f9" stroke="#497899" stroke-width="1.5"/><text x="{x}" y="{y-7}" text-anchor="middle" fill="#174669" font-size="14" font-weight="650">{d["id"]}</text><text x="{x}" y="{y+14}" text-anchor="middle" fill="#35576c" font-size="11">{title}</text></g>')
data=json.dumps({'domains':domains,'operations':ops,'edges':edges},ensure_ascii=False).replace('</','<\\/')
page='''<!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>WP-23 R2 · Domain Ownership</title>
<style>body{font:14px system-ui,Arial,sans-serif;background:#f5f7fa;color:#223042;margin:0}header{background:#153a56;color:white;padding:24px}h1{margin:0 0 6px;font-size:21px}main{max-width:1210px;margin:auto;padding:18px}section{background:white;padding:17px;border-radius:12px;border:1px solid #d6dee5;margin-bottom:16px}svg{width:100%;height:auto;border:1px solid #e2e8ef;border-radius:10px}.node{cursor:pointer}.node:hover rect,.node.selected rect{fill:#c9e5f6;stroke:#176caa;stroke-width:3}button{cursor:pointer;border:1px solid #a5bfd3;background:white;padding:8px 12px;border-radius:7px}input{padding:9px;border-radius:7px;border:1px solid #a5bfd3;min-width:250px}li{margin:8px 0}code{font-size:11px;overflow-wrap:anywhere}small{color:#62778b}#detail{line-height:1.7;max-height:520px;overflow:auto}.edge.dimmed{opacity:.07!important}.node.dimmed{opacity:.15} .grid{display:grid;grid-template-columns:2fr 1fr;gap:15px}@media(max-width:900px){.grid{grid-template-columns:1fr}}.warn{font-weight:600;color:#804522}summary{cursor:pointer} .op{border-bottom:1px solid #eee;padding:9px 3px}</style>
<header><h1>WP-23 R2 · Canonical Domain Decomposition & Physical Ownership</h1><div>12 доменов · 32 исходно подтверждённые операции · 67 физических величин · 83 связи (34 междоменные)</div></header>
<main><section><strong>Граница доказательства:</strong> отображённая структура — <b>source-anchored</b>. Она не подтверждает исключительное владение всеми устройствами во всех runtime-режимах. Физическая энергия EN/ISO и нормативные оценки ÖNORM разведены; 188 переименований отложены.</section>
<div class="grid"><section><h2>Домены и междоменные связи</h2><svg viewBox="0 0 1120 780" role="img" aria-label="Domain dependency graph">''' + ''.join(s) + '''</svg><small>Нажмите на домен. Толщина линии зависит от числа связей; стрелки не означают подтверждённую обратную связь одного часа.</small></section>
<section><h2>Исходные доказательства</h2><input id="filter" placeholder="Фильтр операции, пути, домена" aria-label="Поиск"/><p><button id="reset">Все домены</button></p><div id="detail"></div></section></div></main>
<script type="application/json" id="payload">'''+data+'''</script><script>
const data=JSON.parse(document.getElementById('payload').textContent), box=document.getElementById('detail');let selected='';
function esc(s){const e=document.createElement('span');e.textContent=String(s);return e.innerHTML;}
function render(){document.querySelectorAll('.node').forEach(n=>{n.classList.toggle('selected',n.dataset.id===selected);n.classList.toggle('dimmed',!!selected&&n.dataset.id!==selected)});
document.querySelectorAll('.edge').forEach(e=>e.classList.toggle('dimmed',!!selected&&e.dataset.from!==selected&&e.dataset.to!==selected));
let q=document.getElementById('filter').value.toLowerCase();let domain=data.domains.find(d=>d.id===selected);
let shown=data.operations.filter(o=>(!selected||o.domain===selected)&&[o.id,o.operation,o.domain,o.source.file].join(' ').toLowerCase().includes(q));
let heading=domain?'<h3>'+esc(domain.title)+'</h3><p>'+esc(domain.responsibility)+'</p>':'<h3>Все операции</h3>';
box.innerHTML=heading+'<p><small>Показано: '+shown.length+' / '+data.operations.length+'</small></p>'+shown.map(o=>'<div class="op"><b>'+esc(o.id)+'</b><br>'+esc(o.operation)+'<br><small>'+esc(o.lifecycle)+' · '+esc(o.qualification)+'</small><br><code>'+esc(o.source.file)+':'+o.source.line+'</code></div>').join('');}
document.querySelectorAll('.node').forEach(n=>{n.addEventListener('click',()=>{selected=n.dataset.id;render()});n.addEventListener('keydown',e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();selected=n.dataset.id;render()}})});
document.getElementById('filter').addEventListener('input',render);document.getElementById('reset').addEventListener('click',()=>{selected='';document.getElementById('filter').value='';render()});render();</script></html>'''
(out/'WP23_R2_DOMAIN_VIEWER.html').write_text(page,encoding='utf-8')
print('WP23_R2_VIEWER',len(page.encode('utf-8')))

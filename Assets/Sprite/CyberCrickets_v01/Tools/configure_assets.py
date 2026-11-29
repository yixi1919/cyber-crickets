from pathlib import Path
from PIL import Image
import json, re, hashlib, html

root = Path('Assets/Sprite/CyberCrickets_v01')
assets = json.loads((root/'SourceManifest.json').read_text(encoding='utf-8-sig'))
template = Path('Assets/Sprite/Button1/Sprite-0001.png.meta').read_text(encoding='utf-8')
catalog = []
for asset in assets:
    p = root / asset['kind'] / (asset['id'] + '.png')
    im = Image.open(p)
    w, h = im.size
    alpha = im.getchannel('A')
    assert im.mode == 'RGBA' and alpha.getextrema() == (0, 255), p
    meta_path = Path(str(p) + '.meta')
    existing = meta_path.read_text(encoding='utf-8') if meta_path.exists() else template
    guid = re.search(r'^guid: (\w+)', existing, re.M)[1]
    meta = re.sub(r'^guid: \w+', 'guid: ' + guid, template, flags=re.M)
    meta = meta.replace('textureCompression: 1', 'textureCompression: 0')
    meta = meta.replace('spriteMeshType: 1', 'spriteMeshType: 0')
    meta = meta.replace('spriteGenerateFallbackPhysicsShape: 1', 'spriteGenerateFallbackPhysicsShape: 0')
    entry = {'id': asset['id'], 'name': asset['name'], 'path': str(p).replace('\\', '/'), 'width': w, 'height': h, 'guid': guid, 'alpha': True, 'sprites': []}
    if asset['kind'] == 'Units':
        bbox = alpha.point(lambda v: 255 if v > 16 else 0).getbbox()
        # Ground sprites anchor to their feet. Flying views anchor to body center.
        flying = asset['id'][:3] in ('U14', 'U15', 'U16')
        pivot_y = 0.5 if flying else (h - bbox[3]) / h
        meta = meta.replace('alignment: 0', 'alignment: 9', 1)
        meta = meta.replace('spritePivot: {x: 0.5, y: 0.5}', 'spritePivot: {x: 0.5, y: %.8f}' % pivot_y, 1)
        meta = meta.replace('spritePixelsToUnits: 100', 'spritePixelsToUnits: %s' % w, 1)
        # Retain detail for the same sprites in unit cards; no need to modify source PNGs.
        meta = meta.replace('maxTextureSize: 2048', 'maxTextureSize: 256')
        entry['pivot'] = [0.5, pivot_y]
        entry['sprites'] = [{'name': asset['id'], 'rect': [0, 0, w, h]}]
    else:
        meta = meta.replace('spriteMode: 1', 'spriteMode: 2')
        snippets = []
        table = []
        for i, name in enumerate(asset['names']):
            row, col = divmod(i, asset['cols'])
            if asset['id'] == 'UI_Components':
                # Generated atlas has deliberately uneven row heights and wider health bars.
                ys = [0, 450, 630, 980, h]
                xs = [0, 330, 625, 925, w] if row < 3 else [0, 400, 790, 1010, w]
                region = (xs[col], ys[row], xs[col+1], ys[row+1])
            else:
                region = (round(col*w/asset['cols']), round(row*h/asset['rows']), round((col+1)*w/asset['cols']), round((row+1)*h/asset['rows']))
            box = alpha.crop(region).point(lambda v: 255 if v > 16 else 0).getbbox()
            assert box is not None, name
            left, top, right, bottom = box
            left = max(region[0], region[0] + left - 3)
            top = max(region[1], region[1] + top - 3)
            right = min(region[2], region[0] + right + 3)
            bottom = min(region[3], region[1] + bottom + 3)
            x, y, sw, sh = left, h-bottom, right-left, bottom-top
            border = [0, 0, 0, 0]
            if name.startswith(('Card_', 'Panel_', 'Button_')):
                b = min(72 if name.startswith('Panel_') else 36, sw//3, sh//3)
                border = [b]*4
            sid = hashlib.md5((asset['id'] + name).encode()).hexdigest()
            fid = 21300000 + i*2
            snippets.append(f'''    - serializedVersion: 2
      name: {name}
      rect:
        serializedVersion: 2
        x: {x}
        y: {y}
        width: {sw}
        height: {sh}
      alignment: 0
      pivot: {{x: 0.5, y: 0.5}}
      border: {{x: {border[0]}, y: {border[1]}, z: {border[2]}, w: {border[3]}}}
      outline: []
      physicsShape: []
      tessellationDetail: 0
      bones: []
      spriteID: {sid}
      internalID: {fid}
      vertices: []
      indices:
      edges: []
      weights: []''')
            table.append(f'      {name}: {fid}')
            entry['sprites'].append({'name': name, 'rect': [x, y, sw, sh], 'border': border})
        meta = meta.replace('    sprites: []', '    sprites:\n' + '\n'.join(snippets))
        meta = meta.replace('    nameFileIdTable: {}', '    nameFileIdTable:\n' + '\n'.join(table))
    meta_path.write_text(meta, encoding='utf-8')
    catalog.append(entry)

(root/'AssetCatalog.json').write_text(json.dumps(catalog, ensure_ascii=False, indent=2), encoding='utf-8')
units = sorted((a for a in catalog if a['id'].startswith('U') and not a['id'].startswith('UI')), key=lambda a:a['id'])
cards = ''.join(f'<figure><img src="Units/{a["id"]}.png"><figcaption>{a["id"][:3]} {html.escape(a["name"])}</figcaption><div class="scale"><img src="Units/{a["id"]}.png" width="32" height="32"><img src="Units/{a["id"]}.png" width="48" height="48"></div></figure>' for a in units)
atlases = ''.join(f'<figure class="atlas"><img src="{a["path"].split("CyberCrickets_v01/")[1]}"><figcaption>{html.escape(a["name"])}</figcaption></figure>' for a in catalog if not a in units)
page = '''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><title>赛博斗蛐蛐 素材预览</title><style>body{font:16px system-ui;background:#171f29;color:#e0e7ed;padding:30px;max-width:1400px;margin:auto}h1{font-size:28px}p{color:#acb8c5}.grid{display:grid;grid-template-columns:repeat(5,1fr);gap:14px}figure{margin:0;background:#344250;border:1px solid #526273;border-radius:10px;padding:14px}figure>img{width:100%;height:160px;object-fit:contain}figcaption{text-align:center;margin-top:12px}.scale{display:flex;gap:16px;align-items:center;justify-content:center;height:64px}.scale img{object-fit:contain}.atlases{display:grid;grid-template-columns:repeat(3,1fr);gap:14px;margin-top:24px}.atlas>img{height:auto}@media(max-width:800px){.grid{grid-template-columns:repeat(3,1fr)}.atlases{grid-template-columns:1fr}}</style><h1>赛博斗蛐蛐 素材预览</h1><p>20种单位 · 16个UI组件 · 16个功能图标 · 4个阵营底环。每个单位下方显示32与48像素缩略图；此页只预览，不运行战斗。</p><div class="grid">''' + cards + '</div><div class="atlases">' + atlases + '</div></html>'
(root/'Preview.html').write_text(page, encoding='utf-8')
print('Configured', len(catalog), 'PNG textures with', sum(len(a['sprites']) for a in catalog), 'sprites; all RGBA alpha verified.')

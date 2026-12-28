// Real people screaming in pain, for crashes (7.6). All CC0 on Freesound (checked 2026-12-25); X agreed to these 16 that day.
// Freesound's public high-quality previews (128 kbps), kept out of git with the other recordings. Then: node Tools/cut_sounds.js
//   node Tools/fetch_screams.js
const fs = require('fs'), path = require('path');
const out = path.join(__dirname, '..', 'Assets/ThirdParty/Sonniss/Freesound'); fs.mkdirSync(out, { recursive: true });
const FILES = ['764/764370_16535253', '876/876656_13079959', '325/325548_2826150', '583/583595_4679127', '556/556976_12497831', '671/671355_14659426', '699/699908_14248622', '879/879834_19569023',
  '513/513318_6384353', '384/384213_6528566', '319/319258_989468', '618/618112_5620304', '673/673306_13324371', '208/208893_2737063', '467/467126_8323375', '850/850699_9616576'];
(async () => {
  for (const f of FILES) {
    const id = f.split('/')[1].split('_')[0], dest = path.join(out, id + '.mp3'); if (fs.existsSync(dest)) { console.log('have', id); continue; }
    const r = await fetch(`https://cdn.freesound.org/previews/${f}-hq.mp3`), type = r.headers.get('content-type') || ''; if (!r.ok || !/audio|octet/.test(type)) { console.log('FAILED', id, r.status, type); continue; }
    const b = Buffer.from(await r.arrayBuffer()); fs.writeFileSync(dest, b); console.log(id, (b.length / 1e6).toFixed(2) + ' MB');
    require('child_process').execFileSync('ffmpeg', ['-v', 'error', '-y', '-i', dest, '-ac', '1', '-c:a', 'pcm_s16le', dest.replace('.mp3', '.wav')]); // cut_sounds.js reads WAV
  }
})();

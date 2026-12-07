// Free asset fetcher. Run from the project root:
//   node Tools/fetch_assets.js environment        Poly Haven CC0 assets, no account needed
//   node Tools/fetch_assets.js shortlist          Writes Tools/vehicle_candidates.json from Sketchfab search
//   node Tools/fetch_assets.js vehicles           Downloads entries with "approved": true
//                                                 (requires env var SKETCHFAB_TOKEN)
//   node Tools/fetch_assets.js playercars         The player's cars with interiors (7.4b; SKETCHFAB_TOKEN), then
//                                                 run Tools/blender/prep_cars.py
// Every download is recorded in ASSET_CREDITS.md. CC BY assets legally require that credit.
const fs = require('fs'), path = require('path');
const ROOT = path.join(__dirname, '..');
const HEADERS = { 'User-Agent': 'SurviveI95-AssetFetch/1.0' };
const CANDIDATES = path.join(__dirname, 'vehicle_candidates.json');
const CREDITS = path.join(ROOT, 'ASSET_CREDITS.md');
const ALLOWED = ['cc0', 'by'];
const BRANDS = /porsche|mercedes|bmw|ford|chevrolet|chevy|chrysler|dodge|toyota|honda|nissan|tesla|audi|volvo|volkswagen|vw\b|mclaren|ferrari|lamborghini|jeep|gmc|yamaha|harley|kawasaki|suzuki|ducati|oshkosh|magirus|peterbilt|kenworth|freightliner|mack\b|fatboy|fallout/i;

const ENV = {
  textures: ['asphalt_02', 'worn_asphalt', 'road_damaged', 'gravel_road', 'asphalt_snow', 'grass_ground', 'brushed_concrete',
    // City surfaces (5.4): stucco grain for walls, clay and concrete roof tiles, tilt-up concrete.
    'grey_plaster', 'painted_plaster_wall', 'clay_roof_tiles_02', 'grey_roof_tiles', 'concrete_wall_004'],
  // "id@4k" asks for a sharper file; the sky fills the screen, so the main one needs it.
  hdris: ['derelict_highway_noon', 'evening_road_01', 'citrus_orchard_road_puresky', 'autumn_field_puresky', 'kloofendal_48d_partly_cloudy_puresky@4k', 'qwantani_sunset_puresky@4k', 'qwantani_dusk_2_puresky@4k', 'qwantani_night_puresky@4k'], // the last three: the sky through dusk into night (5b.3b)
  models: ['concrete_road_barrier', 'street_lamp_01', 'pine_tree_01', 'grass_medium_01'],
  // Overpass is an open-license lookalike of the US highway sign typeface.
  fonts: [{ file: 'Overpass-Bold.ttf', url: 'https://github.com/RedHatOfficial/Overpass/raw/master/fonts/ttf/Overpass-Bold.ttf', credit: 'Overpass (font) by Delve Withrington / Red Hat, SIL Open Font License 1.1, https://overpassfont.org' },
    // Barlow Semi Condensed is the dashboard font for the HUD.
    { file: 'BarlowSemiCondensed-Bold.ttf', url: 'https://github.com/google/fonts/raw/main/ofl/barlowsemicondensed/BarlowSemiCondensed-Bold.ttf', credit: 'Barlow Semi Condensed (font) by Jeremy Tribby, SIL Open Font License 1.1, https://tribby.com/fonts/barlow/' },
    { file: 'BarlowSemiCondensed-Medium.ttf', url: 'https://github.com/google/fonts/raw/main/ofl/barlowsemicondensed/BarlowSemiCondensed-Medium.ttf', credit: 'Barlow Semi Condensed (font) by Jeremy Tribby, SIL Open Font License 1.1, https://tribby.com/fonts/barlow/' }]
};
const VEHICLES = {
  sedan: 'sedan car', coupe: 'coupe car', hatchback: 'hatchback', convertible: 'convertible car', station_wagon: 'station wagon',
  luxury: 'luxury car', pickup: 'pickup truck', suv: 'suv car', minivan: 'minivan', taxi: 'taxi car', semi: 'semi truck',
  box_truck: 'box truck', delivery_van: 'delivery van', tanker: 'fuel tanker truck', motorhome: 'motorhome rv',
  fifth_wheel: 'fifth wheel trailer', suv_boat: 'boat trailer', motorcycle_cruiser: 'cruiser motorcycle',
  motorcycle_sport: 'sport motorcycle', police: 'police car'
};
const sleep = ms => new Promise(r => setTimeout(r, ms));

async function json(url, headers) {
  const r = await fetch(url, { headers: { ...HEADERS, ...headers } });
  if (!r.ok) throw new Error(r.status + ' for ' + url);
  return r.json();
}
async function save(url, dest) {
  fs.mkdirSync(path.dirname(dest), { recursive: true });
  if (fs.existsSync(dest)) return false;
  const r = await fetch(url, { headers: HEADERS });
  if (!r.ok) throw new Error(r.status + ' for ' + url);
  fs.writeFileSync(dest, Buffer.from(await r.arrayBuffer()));
  return true;
}
function credit(line) {
  const old = fs.existsSync(CREDITS) ? fs.readFileSync(CREDITS, 'utf8') : '# Asset credits\n\n';
  if (!old.includes(line)) fs.writeFileSync(CREDITS, old + '- ' + line + '\n');
}

async function environment() {
  const base = path.join(ROOT, 'Assets', 'ThirdParty', 'PolyHaven');
  for (const id of ENV.textures) {
    const f = await json('https://api.polyhaven.com/files/' + id);
    for (const map of ['Diffuse', 'nor_gl', 'Rough']) {
      if (!f[map]) { console.log('  missing', id, map); continue; }
      await save(f[map]['2k'].jpg.url, path.join(base, 'Textures', id, id + '_' + map + '.jpg'));
    }
    console.log('texture', id); credit(id + ' (texture), Poly Haven, CC0, https://polyhaven.com/a/' + id);
  }
  for (const entry of ENV.hdris) {
    const [id, size = '2k'] = entry.split('@');
    const f = await json('https://api.polyhaven.com/files/' + id);
    await save(f.hdri[size].hdr.url, path.join(base, 'Skies', id + '.hdr'));
    console.log('sky', id); credit(id + ' (HDRI), Poly Haven, CC0, https://polyhaven.com/a/' + id);
  }
  for (const font of ENV.fonts) {
    await save(font.url, path.join(ROOT, 'Assets', 'ThirdParty', 'Fonts', font.file));
    console.log('font', font.file); credit(font.credit);
  }
  for (const id of ENV.models) {
    const g = (await json('https://api.polyhaven.com/files/' + id)).gltf['2k'].gltf;
    await save(g.url, path.join(base, 'Models', id, id + '.gltf'));
    for (const [rel, file] of Object.entries(g.include || {})) await save(file.url, path.join(base, 'Models', id, rel));
    console.log('model', id); credit(id + ' (model), Poly Haven, CC0, https://polyhaven.com/a/' + id);
  }
}

async function shortlist() {
  const out = {};
  for (const [vehicle, q] of Object.entries(VEHICLES)) {
    out[vehicle] = [];
    for (const license of ALLOWED) {
      const d = await json('https://api.sketchfab.com/v3/search?type=models&downloadable=true&sort_by=-likeCount&count=24&license=' + license + '&q=' + encodeURIComponent(q));
      d.results.filter(m => m.faceCount > 12000 && m.faceCount < 300000).forEach(m => out[vehicle].push({
        name: m.name, uid: m.uid, url: m.viewerUrl, author: m.user.displayName, license, faces: m.faceCount,
        likes: m.likeCount, brandRisk: BRANDS.test(m.name), approved: false
      }));
      await sleep(400);
    }
    out[vehicle].sort((a, b) => a.brandRisk - b.brandRisk || b.likes - a.likes);
  }
  fs.writeFileSync(CANDIDATES, JSON.stringify(out, null, 2));
  for (const [v, list] of Object.entries(out)) console.log(v.padEnd(20), String(list.filter(x => !x.brandRisk).length).padStart(3), 'no-brand candidates | top:', (list[0] || {}).name || 'NONE');
}

async function vehicles() {
  const token = process.env.SKETCHFAB_TOKEN;
  if (!token) throw new Error('Set the SKETCHFAB_TOKEN environment variable first.');
  const data = JSON.parse(fs.readFileSync(CANDIDATES, 'utf8'));
  for (const [vehicle, list] of Object.entries(data)) for (const m of list.filter(x => x.approved)) {
    if (!ALLOWED.includes(m.license)) throw new Error('Blocked license: ' + m.name);
    const dest = path.join(ROOT, 'Tools', 'Downloads', vehicle, m.uid + '.zip');
    if (fs.existsSync(dest)) continue; // avoids spending API rate limit on finished files
    try {
      const d = await json('https://api.sketchfab.com/v3/models/' + m.uid + '/download', { Authorization: 'Token ' + token });
      await save(d.gltf.url, dest);
      console.log('vehicle', vehicle, m.name);
      credit(`"${m.name}" by ${m.author}, ${m.license === 'by' ? 'CC BY 4.0' : 'CC0'}, ${m.url}`);
    } catch (e) { console.log('FAILED', vehicle, m.name, e.message); }
    await sleep(800);
  }
}

// Plants and roadside props for the city (5.4b, 5.4c): Poly Haven CC0 at 1k, and three CC BY palms from Sketchfab.
const PLANTS = {
  polyhaven: ['island_tree_01', 'island_tree_02', 'island_tree_03', 'shrub_01', 'shrub_02', 'shrub_03', 'shrub_04', 'searsia_lucida', 'grass_bermuda_01', 'grass_medium_02', 'modular_chainlink_fence', 'modular_electricity_poles', 'fire_hydrant'],
  sketchfab: [
    { name: 'coconut_palm', uid: '26e787f2ff2e4c0fb004c3b0210805a3' },
    { name: 'curly_palm', uid: '00f2b57dd0e844edbeb116034fa471ec' },
    { name: 'date_palm', uid: 'ced3b31f14f940d0b7480a83e6f8c9c0' },
    { name: 'royal_palm_a', uid: '33e06cb77a1b49d79deb2a941c64230e' },
    { name: 'royal_palm_b', uid: '181b331fcfb34cd0861dfabbe7cafcb8' },
    { name: 'live_oak', uid: '13df7dae1f3840d28a5253c9ca7cfb9d' },
    { name: 'fan_palm_a', uid: '5608b950c50d41ffb4f98bbdfb843477' },
    { name: 'fan_palm_b', uid: '1205a111ed9a4ba8a94077b58a39d10b' },
    { name: 'areca_a', uid: '082d9ccc396d43f99cf8e033bec7e1cb' },
    { name: 'areca_b', uid: 'a71ce76bc9b4452b9ecc6bd7582d34f8' },
  ]
};

async function plants() {
  const base = path.join(ROOT, 'Assets', 'ThirdParty', 'PolyHaven');
  for (const id of PLANTS.polyhaven) {
    const files = (await json('https://api.polyhaven.com/files/' + id)).gltf;
    const g = (files['1k'] || files['2k']).gltf;
    await save(g.url, path.join(base, 'Models', id, id + '.gltf'));
    for (const [rel, file] of Object.entries(g.include || {})) await save(file.url, path.join(base, 'Models', id, rel));
    console.log('model', id); credit(id + ' (model), Poly Haven, CC0, https://polyhaven.com/a/' + id);
  }
  const token = process.env.SKETCHFAB_TOKEN;
  if (!token) throw new Error('Set the SKETCHFAB_TOKEN environment variable first.');
  for (const p of PLANTS.sketchfab) {
    const info = await json('https://api.sketchfab.com/v3/models/' + p.uid);
    const lic = (info.license && info.license.slug) || '';
    if (!/^cc0$|^by$|cc-by$|^cc-by-4/.test(lic) && !/Attribution$|CC0/.test((info.license || {}).label || '')) throw new Error('Blocked license ' + lic + ' for ' + info.name);
    const dest = path.join(ROOT, 'Tools', 'Downloads', 'plants', p.name + '.zip');
    if (!fs.existsSync(dest)) {
      const d = await json('https://api.sketchfab.com/v3/models/' + p.uid + '/download', { Authorization: 'Token ' + token });
      await save(d.gltf.url, dest);
      await sleep(800);
    }
    console.log('plant', p.name, info.name, info.license.label);
    credit(`"${info.name}" by ${info.user.displayName}, ${info.license.label}, ${info.viewerUrl}`);
  }
}

// The player's cars with full interiors (7.4b). Each was checked for where it came from, not only its license: the
// author made it (its part and texture names are the author's own, not a game's: Forza, GTA, NFS or BeamNG rips name
// theirs in telltale ways, and several "free" Sketchfab cars turned out to be those). Badges are removed by
// Tools/blender/prep_cars.py, which turns each download into Assets/ThirdParty/Resources/Cars/<id>.glb.
const PLAYER_CARS = [
  // A rear-drive sport sedan, made in Maya by its author for real-time rendering.
  { id: 'sport_sedan', uid: '342a503c89414637989663f6b72760fe', use: "player's sport sedan; badges, plate and flags removed, resized, parts separated" },
  // A modern V8 coupe, made and rigged in Blender by its author.
  { id: 'muscle', uid: '0eaa7a16796540f29461ddae05ecdeb3', use: "player's muscle car; badges removed, parts separated" },
  // A brandless full-size pickup, no badges to remove.
  { id: 'pickup', uid: '2a3afc6780614a819fb575fee959b3ab', use: "player's pickup; parts separated" },
];

async function playercars() {
  const token = process.env.SKETCHFAB_TOKEN;
  if (!token) throw new Error('Set the SKETCHFAB_TOKEN environment variable first.');
  const { execFileSync } = require('child_process');
  for (const c of PLAYER_CARS) {
    const info = await json('https://api.sketchfab.com/v3/models/' + c.uid);
    if (!/Attribution$|CC0/.test((info.license || {}).label || '')) throw new Error('Blocked license for ' + info.name);
    const dir = path.join(ROOT, 'Tools', 'Downloads', 'playercars', c.id), zip = dir + '.zip';
    if (!fs.existsSync(zip)) {
      const d = await json('https://api.sketchfab.com/v3/models/' + c.uid + '/download', { Authorization: 'Token ' + token });
      await save(d.gltf.url, zip);
      await sleep(800);
    }
    // Windows' own tar (bsdtar) opens zips; Git Bash's would read "C:" as a host name.
    const tar = process.platform === 'win32' ? path.join(process.env.SystemRoot || 'C:\\Windows', 'System32', 'tar.exe') : 'tar';
    if (!fs.existsSync(path.join(dir, 'scene.gltf'))) execFileSync(tar, ['-xf', zip, '-C', (fs.mkdirSync(dir, { recursive: true }), dir)]);
    console.log('player car', c.id, '|', info.name, '|', info.user.displayName, '|', info.license.label);
    credit(`"${info.name}" by ${info.user.displayName}, ${info.license.label === 'CC Attribution' ? 'CC BY 4.0' : info.license.label}, ${info.viewerUrl} (${c.use})`);
  }
}

// Real recordings for 5.9, from the Sonniss GDC Game Audio Bundles (royalty-free, commercial use, no attribution
// required), fetched file by file from the Internet Archive's copies of the bundles.
const SOUNDS = [
  ['2016', 'Pole Position Production - Skoda Octavia 1.6 (2008)/Skoda_Octavia_1.6_t1_onboard_start_stop_idle_blip_steadies_Exhaust_Catalysator.wav'],
  ['2016', 'Pole Position Production - Dodge Challenger 426 Hemi - 1970/Dodge_Challenger_Hemi_-70_t3_onboard_driving_steady_rpms_shutdown_Interior_L.wav'],
  ['2017', 'Pole Position - Ford Ltd Crown Victoria 1990/Ford_LTD_t2_ext_medium_passbys_forward_stop_reverse_CSS5.wav'],
  ['2017', 'Pole Position - Volvo F12 truck 1992/Volvo_F12_truck_t1_exterior_medium_passby_DPA4021.wav'],
  ['2017', 'Pole Position - Volvo F12 truck 1992/Volvo_F12_truck_t11_exterior_slow_passby_Neumann.RSM191.wav'],
  ['2018', 'Pole Position - Volvo 850 SE 2.5 1996/volvo_850_t24_var_sfx_ext_very_distant_horn_various_D100.wav'],
  ['2018', 'Pole Position - Chevrolet Silverado 2012 Tow Truck/chevrolet_silverado_tow_truck_t24_onbrd_var_sfx_horn_various_engine_right_PZM.wav'],
  ['2018', 'Pole Position - Skids & Screeches Tarmac/Skids_Tarmac_t4_exterior_skidding_in_circles_MKH8060_stand.wav'],
  ['2018', 'Pole Position - Skids & Screeches Tarmac/Skids_Tarmac_t3_exterior_skidding_wet_tires_CSS5_handheld.wav'],
  ['2015', 'Coll Anderson - Car Destruction/EFX EXT Car Impacts and Scrapes 19 A.wav'],
  ['2015', 'Coll Anderson - Car Destruction/EFX EXT Metal Impact Smash Move 07 B.M.wav'],
  ['2015', 'Coll Anderson - Car Destruction/EFX EXT Shattered Glass Impact 10 A.wav'],
  ['2015', 'Mechanical Wave - Ambience and Weather/City Day Far Highway Rumble_MB 02.wav'],
  ['2019', '2496SoundEffects - Surround In the City 5.1/Auto Interior On Busy Freeway Driving Fast Windows Open, Car Bys Fast -5.1 LCRLsRsLf.wav'],
  ['2018', 'Fox Audio Post-Production - Planes Passbys – Interior-Exterior/Plane_Passbys_window_02.wav'],
  ['2018', 'Fox Audio Post-Production - Planes Passbys – Interior-Exterior/Plane_Passbys_window_08.wav'],
  ['2017', 'Griffin Sound Design - Chicago Rapid Transit - The L/L_TRAIN_by_open_air_track_center_of_expressway_under_tracks_persp002.wav'],
  // Leaving the pavement: inside a car on a gravel road, and riding over rough ground.
  ['2016', '3maze -  1960 Cadillac DeVille/cadillac_1960_int_drive_gravel_road_001_wide.wav'],
  ['2019', 'Airborne Sound - Vehicles Car Sound Effects 1 Elements/Mazda,3,2011,Ride POV,Medium,Bumpy,Decelerate,Stop.wav'],
];

async function sounds() {
  for (const [year, rel] of SOUNDS) {
    const item = `sonniss-gdc-${year}-game-audio-bundle-normalized`;
    const url = `https://archive.org/download/${item}/${rel.split('/').map(encodeURIComponent).join('/')}`;
    const dest = path.join(ROOT, 'Assets', 'ThirdParty', 'Sonniss', rel);
    try { if (await save(url, dest)) console.log('sound', rel); else console.log('have', rel); }
    catch (e) { console.log('FAILED', rel, e.message); continue; }
    credit(`"${rel.split('/')[1]}" from "${rel.split('/')[0]}", Sonniss GDC ${year} Game Audio Bundle, royalty-free (https://sonniss.com/gameaudiogdc)`);
  }
}

({ environment, shortlist, vehicles, plants, sounds, playercars })[process.argv[2]]().catch(e => { console.error(e.message); process.exit(1); });

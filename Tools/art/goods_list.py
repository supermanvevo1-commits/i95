"""Everything for sale at the gas stations: writes Assets/Resources/Data/goods.json (Sim/StoreVisit.cs) and gives site_prints.py the
packaging to paint. All brands are made up. Run it after a change, then `site_textures.py wares drinks`.

A row: id, name, what it does (shown to the player), what, strength, price, section, sheet, cell, shape, wide, high, deep.
what: coffee, snack, smokes (used on the driver, DriverMind.Treat), tape, ticket, keep (it goes in the trunk), oil, coolant, flat,
jump, water (the trunk, for a breakdown). shape: bag, box, bar, round (a bottle or can on the drinks sheet), tub (a round tin)."""
import json, os
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
G = []
def g(id, name, does, what, strength, price, section, sheet='', cell=-1, shape='box', w=.12, h=.18, d=.06, age=0): G.append(dict(id=id, name=name, does=does, what=what, strength=strength, price=price, section=section, sheet=sheet, cell=cell, shape=shape, w=w, h=h, d=d, age=age))

# ---- made for you or handed over: number keys at the counter
g('coffee', 'Coffee', 'Keeps a tired driver up', 'coffee', 1, 2.49, 'coffee'); g('cafecito', 'Cafecito', 'Small, sweet and very strong', 'coffee', 1.3, 1.75, 'coffee'); g('slush', 'Slush, all three colors', 'Blue is a flavor', 'snack', .5, 2.29, 'coffee')
g('hotdog', 'Hot dog and chips', 'A meal, more or less', 'snack', 1, 6.49, 'hot'); g('cuban', 'Cuban sandwich', 'Pressed. Worth the stop', 'snack', 1.4, 9.49, 'hot'); g('empanada', 'Empanada', 'Beef. Careful, it is lava', 'snack', .8, 2.79, 'hot')
g('plate', 'Food truck plate', 'Made while you wait', 'snack', 1.6, 8.50, 'truck'); g('truckdrink', 'Cold drink', 'Out of the ice chest', 'snack', .5, 2.00, 'truck')
g('smokes', 'Cigarettes', 'Stops the shakes, for now', 'smokes', 1, 9.99, 'counter', 'wares', 48, 'box', .056, .088, .022, 21); g('menthols', 'Menthols', 'The same, but minty', 'smokes', 1, 10.49, 'counter', 'wares', 49, 'box', .056, .088, .022, 21)
g('cigarillos', 'Cigarillos, two pack', 'Smells like a grape', 'smokes', .7, 1.99, 'counter', 'wares', 50, 'box', .05, .12, .015, 21); g('vape', 'Vape, mango ice', 'A cloud of somebody else\'s mango', 'smokes', .9, 17.99, 'counter', 'wares', 51, 'box', .05, .11, .03, 21)
[g('scratch%d' % p, n, does, 'ticket', 1, p, 'tickets', 'tickets', i, 'box', .115, .16, .003, 18) for i, (p, n, does) in enumerate([(1, 'Lucky Gator, $1', 'A dollar of hope'), (2, 'Cafecito Cash, $2', 'Win a week of coffee'), (5, 'Sunshine 7s, $5', 'One in four wins something'), (10, 'I-95 Jackpot, $10', 'Ten thousand, says the ticket'), (20, 'Full Tank, $20', 'The gas money, all of it')])]
g('shot', 'Six Hour Shot', 'Tiny. Not messing around', 'coffee', 1.3, 3.79, 'counter', 'wares', 52, 'box', .04, .10, .04)

# ---- the packets that were already on the shelves (goods sheet, PACKS in site_prints.py), now each for sale
S = [('gatorgums','Gator Gums','Chewy little reptiles','candy',2.49),('mangomania','Mango Mania','Tastes like a color','candy',2.49),('sourswamp','Sour Swamp worms','Your face will do a thing','candy',2.79),('keylime','Key Lime Kicks','Florida, chewable','candy',2.49),
 ('nutjob','Nut Job peanuts','Salted. Very salted','jerky',2.99),('palmpops','Palm Pops','Lollipops for the road','candy',1.99),('fuego','Fuego Curls','Red fingers, red wheel','chips',2.99),('puffs','Pelican Puffs','Mostly air. Good air','chips',2.79),
 ('taffy','Turnpike Taffy','Will take a filling out','candy',2.29),('bigbend','Big Bend bar','Chocolate and caramel','candy',2.19),('honeyhorn','Honey Horn nuts','Sweet, then salty','jerky',3.49),('saltydog','Salty Dog seeds','Something to do with your mouth','jerky',2.29),
 ('cocobolt','Coco Bolt bar','Coconut, and proud of it','candy',2.19),('ropes','Rocket Ropes','Three feet of licorice','candy',2.29),('peachfuzz','Peach Fuzz rings','Everybody wants one','candy',2.49),('crunch','Crunch Line bar','Breakfast, if you squint','candy',1.99),
 ('campfire','Campfire chips','Smoky','chips',3.29),('seasalt','Sea Salt & Lime chips','The sensible bag','chips',3.29),('bayou','BBQ Bayou chips','The one Sam eats','chips',3.29),('chive','Sour Cream & Chive','Kiss nobody','chips',3.29),
 ('orbits','Onion Orbits','Kiss nobody, part two','chips',2.79),('jerkyroad','Jerky Road stick','A meat stick','jerky',1.79),('tropic','Tropic Mix','Raisins and regret','jerky',3.49),('beads','Sweetie Beads','Mostly on the floor by Broward','candy',1.99)]
BARS = (9, 12, 15, 21)
for i, (id, n, does, sec, p) in enumerate(S): g(id, n, does, 'snack', .45 if sec != 'jerky' else .6, p, sec, 'goods', i, 'bar' if i in BARS else 'bag', .15 if i in BARS else .17, .05 if i in BARS else .22, .07)

# ---- drinks sheet: 8 across, 4 down. Rows 0 and 2 bottles, 1 and 3 cans.
D = [('cola','Glade Cola','Cold, brown, correct','snack',.5,2.79,'soda'),('zero','Glade Zero','All of the bubbles, none of the joy','snack',.5,2.79,'soda'),('limon','Limón Springs','Lime, loudly','snack',.5,2.79,'soda'),('orange','Orange Grove','Has met an orange','snack',.5,2.79,'soda'),('keyswater','Keys Water','It\'s Florida. Drink some','water',.3,2.29,'water'),('tea','Razz Tea','Sweet tea with raspberry','snack',.5,2.59,'soda'),('blue','Blue Hole','For athletes and hangovers','snack',.6,2.99,'water'),('grape','Grape Cape','Purple','snack',.5,2.79,'soda'),
 ('volt','Volt Mule','Awake, for better or worse','coffee',1.2,3.99,'energy'),('redpelican','Red Pelican','Gives you a beak','coffee',1.1,3.79,'energy'),('heat','Heat Index','Hot flavored. In a can','coffee',1.2,3.79,'energy'),('hielo','Café con Hielo','Iced coffee in a can','coffee',1,3.49,'energy'),('ginger','Ginger Bite','Settles a stomach','snack',.5,2.49,'soda'),('squall','Squall Line','Blue lightning','coffee',1.1,3.49,'energy'),('guava','Pink Guava','Guava soda','snack',.5,2.29,'soda'),('pina','Piña Fizz','Pineapple soda','snack',.5,2.29,'soda'),
 ('milk','Milk, half gallon','For the house','keep',0,3.89,'milk'),('choco','Chocolate milk','You are never too old','snack',.7,2.69,'milk'),('oj','Orange juice','Somebody in this state squeezed it','snack',.6,3.49,'milk'),('coldbrew','Cold brew','Strong and serious','coffee',1.2,4.29,'energy'),('gallon','Water, gallon','For you, or a thirsty radiator','water',.4,2.49,'water'),('coconut','Coconut water','Healthy, allegedly','snack',.5,3.29,'water'),('protein','Protein shake','Lunch, chalky','snack',.9,4.49,'milk'),('electro','Electro-Lime','For athletes and hangovers','snack',.6,2.99,'water'),
 ('beer1','Causeway Lager','For when you get there','keep',0,2.99,'beer'),('beer2','Swamp Thing IPA','For when you get there. Bitter','keep',0,3.99,'beer'),('beer3','Cerveza Malecón','For when you get there','keep',0,2.79,'beer'),('beer4','Mile Zero Light','Beer, technically','keep',0,2.49,'beer'),('seltzer','Flamingo Seltzer','Hard. Pink. Hard pink','keep',0,3.29,'beer'),('cider','Rusty Anchor Cider','For when you get there','keep',0,3.29,'beer'),('tall','Gator Tall Boy','Twenty-four ounces of bad idea','keep',0,2.99,'beer'),('stout','Night Shift Stout','A sandwich in a can','keep',0,3.99,'beer')]
for i, (id, n, does, what, st, p, sec) in enumerate(D): g(id, n, does, what, st, p, 'cool_' + sec, 'drinks', i, 'round', .07, .20 if (i // 8) % 2 == 0 else .16, .07, 21 if sec == 'beer' else 0)

# ---- the wares sheet: 8 by 8. (cell, id, name, does, what, strength, price, section, shape, w, h, d) and how its packet looks: (words, ground, ink, picture)
W = [
 (0,'jerky','Beef jerky, original','Chews for an hour','snack',.9,8.49,'jerky','bag',.17,.24,.05,('SMOKESTACK\nJERKY',(74,34,20),(255,214,120),'steak')),
 (1,'jerkyhot','Beef jerky, ghost pepper','Chews back','snack',.9,8.99,'jerky','bag',.17,.24,.05,('GHOST\nPEPPER',(150,18,14),(255,230,90),'flame')),
 (2,'gatorjerky','Gator jerky','It is exactly what it says','snack',.9,10.99,'jerky','bag',.17,.24,.05,('GATOR\nJERKY',(28,84,40),(250,240,190),'gator')),
 (3,'pork','Chicharrones','Pork, but loud','snack',.6,2.79,'chips','bag',.18,.26,.07,('CHICHARRÓN',(236,176,40),(130,20,20),'pig')),
 (4,'plantain','Plantain chips','The right answer','snack',.6,2.49,'chips','bag',.17,.24,.06,('MARIQUITAS',(30,120,60),(255,232,90),'plantain')),
 (5,'popcorn','Kettle corn','It gets everywhere','snack',.5,3.49,'chips','bag',.19,.27,.08,('KETTLE\nCORN',(210,30,40),(255,255,255),'pop')),
 (6,'trail','Guava pastries','Two in the pack, one left by Exit 12','snack',.7,3.29,'candy','box',.17,.12,.06,('GUAVA\nPASTRY',(240,200,170),(170,30,60),'pastry')),
 (7,'mints','Mints','Before you see anybody','snack',.2,1.79,'candy','box',.07,.10,.03,('ARCTIC\nMINT',(60,150,220),(255,255,255),'leaf')),
 (8,'catfood','Cat food, 3 lb','Somebody at home will act grateful','keep',0,7.99,'home','bag',.20,.30,.09,('PURRFECT',(120,50,140),(255,240,200),'cat')),
 (9,'cattin','Cat food, tin','Smells like it works','keep',0,1.49,'home','tub',.085,.045,.085,('MISS\nWHISKERS',(230,110,150),(255,255,255),'cat')),
 (10,'dogfood','Dog food, 4 lb','Good boy tax','keep',0,8.99,'home','bag',.21,.31,.09,('GOOD BOY',(200,60,30),(255,250,220),'dog')),
 (11,'treats','Dog treats','You could eat one. Don\'t','keep',0,4.99,'home','bag',.15,.21,.05,('BISCUIT\nTIME',(70,130,190),(255,236,160),'bone')),
 (12,'diapers','Diapers, size 3','The most urgent thing in here','keep',0,14.99,'home','box',.24,.26,.11,('DRY\nBAYOU',(120,200,230),(20,70,150),'baby')),
 (13,'wipes','Baby wipes','Fixes hands, seats, mistakes','keep',0,4.49,'home','box',.19,.10,.10,('SOFT\nWIPES',(210,240,240),(40,130,150),'drop')),
 (14,'formula','Baby formula','Somebody can\'t wait','keep',0,19.99,'home','tub',.11,.15,.11,('FIRST\nSIPS',(250,240,190),(60,100,180),'baby')),
 (15,'tp','Toilet paper, 4 rolls','You\'ll wish you had','keep',0,5.99,'home','box',.23,.22,.11,('CLOUD 95',(170,200,240),(30,60,140),'roll')),
 (16,'condoms','Condoms, 3 pack','Plan ahead','keep',0,6.99,'health','box',.075,.11,.03,('SEATBELT',(18,18,24),(240,200,90),'ring')),
 (17,'condoms12','Condoms, 12 pack','Optimist','keep',0,16.99,'health','box',.10,.13,.05,('SEATBELT\nXII',(120,14,40),(255,220,150),'ring')),
 (18,'aspirin','Painkillers','For the head, after the traffic','snack',.4,6.49,'health','box',.10,.07,.04,('ACHE\nAWAY',(210,30,40),(255,255,255),'pill')),
 (19,'antacid','Antacids','For the gas station sushi','snack',.3,4.99,'health','box',.09,.12,.05,('TUMMY\nTRUCE',(240,150,190),(120,20,80),'pill')),
 (20,'tampons','Tampons, 8','Nobody ever has one','keep',0,7.49,'health','box',.12,.13,.06,('TIDAL',(60,170,190),(255,255,255),'wave')),
 (21,'toothbrush','Toothbrush kit','For the unplanned night','keep',0,3.99,'health','box',.08,.20,.03,('BRUSH\n&GO',(245,245,250),(20,110,200),'tooth')),
 (22,'deo','Deodorant','The car will thank you','keep',0,5.49,'health','box',.065,.15,.035,('DRY\nSEASON',(30,60,110),(120,230,240),'sun')),
 (23,'sunscreen','Sunscreen SPF 50','This is not optional here','keep',0,11.99,'health','box',.08,.17,.04,('SHADE 50',(255,140,30),(255,255,255),'sun')),
 (24,'bandage','Bandages','Small problems only','keep',0,4.29,'health','box',.11,.08,.035,('PATCH\nME UP',(250,230,200),(200,30,40),'cross')),
 (25,'bugspray','Bug spray','They know you\'re here','keep',0,8.49,'health','box',.06,.19,.06,('SKEETER\nBEATER',(40,110,50),(255,230,60),'bug')),
 (26,'eyedrops','Eye drops','You look fine. Officer','snack',.3,5.99,'health','box',.06,.09,.03,('CLEAR\nVIEW',(240,248,255),(20,90,180),'eye')),
 (27,'sleepmask','Neck pillow','For whoever isn\'t driving','keep',0,12.99,'health','box',.22,.20,.10,('SNOOZE\nLANE',(80,80,150),(240,230,255),'moon')),
 (28,'ramen','Cup noodles','There\'s hot water by the coffee','snack',.8,1.99,'grocery','tub',.09,.11,.09,('NOODLE\nNOW',(230,60,30),(255,240,190),'noodle')),
 (29,'bread','White bread','For the house','keep',0,3.49,'grocery','bag',.24,.15,.11,('SUNRISE\nBREAD',(250,220,140),(170,70,20),'loaf')),
 (30,'eggs','Eggs, dozen','Drive like they\'re in the car','keep',0,4.99,'grocery','box',.27,.08,.10,('DOZEN',(230,214,190),(110,70,40),'egg')),
 (31,'pb','Peanut butter','A meal with a spoon','keep',0,4.79,'grocery','tub',.09,.13,.09,('NUTTY\nNORTH',(180,110,40),(255,240,210),'nuts')),
 (32,'cereal','Cereal','Dinner for one','keep',0,5.99,'grocery','box',.18,.27,.06,('GATOR\nLOOPS',(60,170,60),(255,230,40),'rings')),
 (33,'beans','Black beans','Two cans and rice is a plan','keep',0,1.99,'grocery','tub',.075,.11,.075,('FRIJOLES\nNEGROS',(30,30,34),(255,210,70),'beans')),
 (34,'soup','Chicken soup','Somebody has a cold','keep',0,2.79,'grocery','tub',.075,.11,.075,('ABUELA\'S\nSOUP',(200,30,30),(255,250,230),'bowl')),
 (35,'cafe','Ground coffee','Espresso grind, yellow brick','keep',0,5.49,'grocery','box',.10,.17,.06,('CAFÉ\nLA NOCHE',(250,205,30),(190,20,30),'cup')),
 (36,'rice','Rice, 2 lb','For the house','keep',0,3.29,'grocery','bag',.15,.21,.06,('BIG GRAIN',(250,250,245),(30,110,60),'grain')),
 (37,'hotsauce','Hot sauce','Fixes most food','keep',0,2.99,'grocery','box',.05,.17,.05,('DATIL\nDEVIL',(240,110,20),(120,0,0),'flame')),
 (38,'candle','Prayer candle','Can\'t hurt','keep',0,3.99,'home','box',.06,.20,.06,('SAN\nCRISTÓBAL',(30,60,160),(255,220,110),'flame')),
 (39,'batteries','Batteries, AA 8 pack','The remote is dead again','keep',0,9.99,'home','box',.11,.13,.02,('EVERVOLT',(24,24,28),(240,150,30),'battery')),
 (40,'oil','Motor oil, quart','For the little red can on the dash','oil',1,8.99,'auto','box',.11,.23,.07,('TURNPIKE\n5W-30',(20,40,110),(255,210,40),'drop')),
 (41,'coolant','Coolant','For when the needle climbs','coolant',1,14.99,'auto','box',.15,.27,.09,('CHILL\nFACTOR',(40,190,90),(250,255,240),'snow')),
 (42,'flat','Tire sealant','Gets a flat to the next exit','flat',1,12.99,'auto','box',.075,.24,.075,('LIMP\nHOME',(230,40,30),(255,255,255),'tire')),
 (43,'jump','Jumper cables','Now you need a second car','jump',1,24.99,'auto','box',.22,.22,.09,('CLAMP\nCHAMP',(250,190,20),(20,20,24),'bolt')),
 (44,'tape','Duct tape and zip ties','Patches the worst of the damage','tape',1,24.99,'auto','box',.13,.13,.06,('FIX IT\nISH',(150,154,160),(180,20,20),'roll')),
 (45,'freshener','Air freshener, palm tree','Vanilla, aggressively','keep',0,2.49,'auto','box',.09,.16,.005,('VANILLA\nPALM',(20,130,100),(255,240,190),'palm')),
 (46,'washer','Washer fluid','Lovebugs. Both seasons','keep',0,4.99,'auto','box',.16,.28,.10,('BUG OFF',(40,130,230),(255,255,255),'bug')),
 (47,'booster','Octane booster','Two more points, in theory','booster',1,9.99,'auto','box',.07,.20,.07,('HI-TEST',(140,16,30),(255,255,255),'bolt')),
 (48,'','','','',0,0,'','',0,0,0,('CAUSEWAY\nREDS',(200,24,30),(255,255,255),'band')),
 (49,'','','','',0,0,'','',0,0,0,('KEY LIME\nMENTHOL',(20,130,90),(255,255,255),'band')),
 (50,'','','','',0,0,'','',0,0,0,('GRAPE\nCAPE',(90,40,140),(230,200,255),'band')),
 (51,'','','','',0,0,'','',0,0,0,('CLOUD\nMANGO',(255,170,40),(255,255,255),'cloud')),
 (52,'','','','',0,0,'','',0,0,0,('SIX\nHOUR',(230,30,40),(255,240,80),'bolt')),
 (53,'charger','Phone charger','Three feet, dies in a month','keep',0,14.99,'home','box',.10,.17,.03,('JUICE\nLINE',(245,245,248),(230,60,90),'plug')),
 (54,'earbuds','Earbuds','One side works','keep',0,9.99,'home','box',.09,.12,.03,('BUDZ',(30,30,36),(90,230,200),'note')),
 (55,'cards','Playing cards','For the traffic','keep',0,3.99,'home','box',.063,.09,.018,('ACES 95',(190,20,40),(255,255,255),'spade')),
 (56,'torch','Flashlight','For what\'s making that noise','keep',0,8.99,'home','box',.09,.20,.05,('NIGHT\nLAMP',(250,210,30),(20,20,24),'bulb')),
 (57,'poncho','Rain poncho','It rains at three. Every day','keep',0,3.99,'home','box',.14,.18,.03,('3 PM\nPONCHO',(60,120,200),(255,250,180),'drop')),
 (58,'','','','',0,0,'','',0,0,0,('MARLIN\nGOLD',(220,180,60),(120,20,20),'band')),
 (59,'','','','',0,0,'','',0,0,0,('NIGHT\nHERON',(16,16,24),(210,214,224),'band')),
 (60,'','','','',0,0,'','',0,0,0,('SANTO\nDOMINGO',(250,246,236),(20,50,130),'band')),
 (61,'flowers','Gas station roses','It\'s the thought','keep',0,7.99,'home','box',.12,.30,.06,('SORRY',(250,220,230),(200,20,60),'heart')),
 (62,'greeting','Birthday card','Somebody will notice you didn\'t','keep',0,4.99,'home','box',.13,.18,.006,('HAPPY\nBIRTHDAY',(255,120,170),(255,255,255),'star')),
 (63,'toy','Toy gator','Squeaks','keep',0,6.99,'home','box',.17,.17,.09,('SQUEAKY\nGATOR',(110,200,70),(20,70,30),'gator')),
]
for c, id, n, does, what, st, p, sec, shape, w, h, d, art in [r if len(r) == 13 else None for r in W]:
    if id: g(id, n, does, what, st, p, sec, 'wares', c, shape, w, h, d)
WARES = [r[12] for r in W]
if __name__ == '__main__':
    out = os.path.join(ROOT, 'Assets', 'Resources', 'Data', 'goods.json')
    with open(out, 'w', encoding='utf-8', newline='\n') as f: f.write('{ "note": "Written by Tools/art/goods_list.py, where it is explained: change it there.",\n  "goods": [\n' + ',\n'.join('    ' + json.dumps(x, ensure_ascii=False) for x in G) + '\n  ] }\n')
    print(len(G), 'goods;', len(set(x['id'] for x in G)), 'ids;', len(WARES), 'wares')

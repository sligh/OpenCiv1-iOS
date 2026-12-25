namespace OpenCiv1.Scenarios
{
	/// <summary>
	/// Made by ios/Scenarios/make-maps.py from the coastlines of Natural Earth (public domain), don't change it here.
	/// The letters are desert, plains, grassland, forest, hills, mountains, tundra, arctic, swamp, jungle, water (.) and river
	/// </summary>
	public static class ScenarioMaps
	{
		public const string Letters = "dpgfhmtasj.r";

		public const string World = @"
ataaataaataatataaaaaataataataaaaaattaataaaaaataaaataaaaaaaaaaaaattaaaaaaaaaaaaat
.........a...aaaa....aaaaaaaaaa...............................aaaa..............
......ttttt.tt.ttt.....aaaaaaa.............................ttttttttttr..t.......
.tttttttttt..tttt.tt....aaaaa.............mttfftf.....ttttttrttttttttrtttttttt..
.ttttttttttttttt...tt...aaa...a.........mtttffftftffttthrtttrrtttttttrtthtttttt.
fftmmttttfttft....tf....aa............fgmgg.ffffffftfffhrrftfrffftffrrhtfftfff..
.t..mmfftftftt...tttt.................fffg...ggffffftffhfrtffrftffrrrhtf...t....
.....mffffffht....ftft............gf.....f..ffftfrrrrfhhfrrffrrfrrrhthft...f....
.....mmpfffpfftf.ttfff...........g.g...g...gfpggfgpfrghfffrppprprffhfff.........
.....hmmhpfh.fttfffffff..........g.fg.ggfgggffprpgpgrghffprrpffffffffffrr.......
......hmpffhftfftffftf.............g..rggggfffprpgggrghffpfrffmfffrrfffr........
......hmpphppffffffff.f..............fggrrfggfgrfgpgrppppppddmmddddrrrrr........
......hhmpppprfffgrrg..............fggmmmrrrrgprgppprggpggpddddddddppgrf........
......hhmmhgprgffrrfg...............ggmpgfggrr...gpgrdddpppmmddppppppgg.........
......hhhmfpprrggrh..............pphhh.hp.pghp....mmmppppppmdpddpppgpf..g.......
......phhmfppprgphh..............hpph...pg.hp..phhpgm.pppmmmdddpppgppf..........
......dhpmmgggrrrr...............ppp.....h.p..hhhhhgg.ppdmdddpddrrg....gf.......
.......hhdpgpprrhh...............pp........g..hpprrhg.ddpdddhhdmrrrr.f.g........
.......ddhmppgrghp..................hhpp.........grrmhddhmmhdhhdgrrg.ggg........
........ddmppgrgg................ghhhpppg........pgrmmdhhrmmhmmdgggp..g.........
........dddppgrgg................dhddddddd.ddddrdddrrpphdrhmmhdhggrr............
.........ddhp...g...............dddddddddddddddr.ddpd.ddrrrrmmmhrrrg............
..........dhd...................dddddddddddddddr..ddd...rpprrrmmgggp............
...........hh..................ddddddddddddddddrd.dpddd..dppprjgjg..............
...........dh.g..g.g...........ddddddddddddddddrd..dpdd...pg..jrr...............
.............hgj...............dpprrrppppdpdppprdd..dd....hg...jr..jj...........
..............jj...............gpgrprrpgpppgpgprdhp.......p.....rg..j...........
...............jjjjgp...........pprgprrpgggppggrphggg...........................
.................pmgpg..........jjjgjjrjjjjjjjjrghppp......g........j...........
..................mjjjjj................gjjjgjgrpgppg...........j.j.............
.................mjjjjjj................gjrrrrggppp...............j.............
.................mrrrrrrrg..............jrrjgrjgphp...............j...jg........
.................mjjjjjjsgpg............rrjjjrjppp...............j.....jj.......
.................msjjjjsjpgg.............ppgprpghp...............gj.............
..................mjssjjjpp..............ppgpgppgpp...................p.........
..................mmppppppg.............pggggrrgpp..p................dd.d.......
...................pmpprpgp.............ppppggrrr...p...............ddddd.......
...................dmprrphp..............dddgppgg...p..............ddddddh......
...................mmprpp................pddpppp..................dddddddp......
...................mpgrgg.................ddppgp..................dddddddh......
...................mgprp..................ddpgm....................dddddrp......
...................mgprg...................dpp.....................pp..rrp......
...................mpgp.................................................dp...h..
...................mh........................................................g..
...................mp.......................................................g...
..................mp........................................................h...
..................ht............................................................
..................hh............................................................
...................h............................................................
aaaaaattaaaaaaaaataaaaaaaaataaaaaaaaaaaaaaaaaaaaaaataaaaataaaaattataaaaaaaaaaaaa";

		public static readonly Dictionary<string, (int X, int Y)> WorldPlaces = new()
		{
			["Romans"] = (40, 15),
			["Babylonians"] = (51, 19),
			["Germans"] = (40, 9),
			["Egyptians"] = (47, 20),
			["Americans"] = (17, 16),
			["Greeks"] = (43, 16),
			["Indians"] = (58, 21),
			["Russians"] = (49, 8),
			["Zulus"] = (47, 39),
			["French"] = (36, 12),
			["Aztecs"] = (12, 24),
			["Chinese"] = (66, 18),
			["English"] = (35, 10),
			["Mongols"] = (64, 12),
			["London"] = (35, 10),
			["Paris"] = (36, 12),
			["Berlin"] = (40, 9),
			["Vienna"] = (42, 11),
			["Istanbul"] = (46, 16),
			["Moscow"] = (49, 8),
			["Petrograd"] = (46, 6),
			["Washington"] = (17, 16),
			["Tokyo"] = (71, 18),
			["Munich"] = (39, 11),
			["Marseille"] = (37, 14),
			["Kiev"] = (46, 10),
			["Edinburgh"] = (34, 7),
			["Cairo"] = (47, 20),
			["Baghdad"] = (51, 19),
			["Angora"] = (48, 16),
			["Damascus"] = (49, 18),
			["New York"] = (18, 14),
			["Chicago"] = (15, 15),
			["New Orleans"] = (14, 20),
			["Los Angeles"] = (7, 18),
			["Seattle"] = (6, 12),
			["Denver"] = (11, 16),
			["Osaka"] = (69, 18),
			["Seoul"] = (67, 17),
			["Mukden"] = (68, 15),
			["Sapporo"] = (72, 14),
			["Omsk"] = (57, 8),
			["Irkutsk"] = (64, 9),
			["Vladivostok"] = (70, 13),
			["Tashkent"] = (56, 15),
			["Tsaritsyn"] = (51, 11),
			["Algiers"] = (37, 18),
			["Dakar"] = (31, 25),
			["Saigon"] = (64, 26),
			["Cape Town"] = (43, 41),
			["Bombay"] = (58, 24),
			["Calcutta"] = (61, 23),
			["Delhi"] = (58, 21),
			["Sydney"] = (73, 41),
			["Perth"] = (67, 40),
			["Ottawa"] = (18, 12),
			["Vancouver"] = (6, 10),
			["Lagos"] = (37, 28),
			["Nairobi"] = (49, 31),
			["Singapore"] = (64, 29),
			["Windhoek"] = (42, 37),
			["Zanzibar"] = (49, 33),
			["Tsingtao"] = (67, 19),
			["Peking"] = (66, 15),
			["Mecca"] = (50, 23),
			["Hanoi"] = (64, 23),
		};

		public static readonly Dictionary<string, (int X, int Y)> WorldPlaces1962 = new()
		{
			["Moscow"] = (49, 8),
			["Washington"] = (17, 16),
			["London"] = (35, 10),
			["Paris"] = (36, 12),
			["Berlin"] = (40, 9),
			["Peking"] = (66, 15),
			["Delhi"] = (58, 21),
			["Cairo"] = (47, 20),
			["Leningrad"] = (46, 6),
			["Kiev"] = (46, 10),
			["Warsaw"] = (43, 9),
			["Bonn"] = (38, 11),
			["Budapest"] = (43, 12),
			["Rome"] = (40, 15),
			["Marseille"] = (37, 14),
			["Madrid"] = (34, 15),
			["Edinburgh"] = (34, 7),
			["Volgograd"] = (51, 11),
			["Sverdlovsk"] = (55, 7),
			["Novosibirsk"] = (59, 8),
			["Tashkent"] = (56, 15),
			["Irkutsk"] = (64, 9),
			["Vladivostok"] = (70, 13),
			["Havana"] = (17, 24),
			["New York"] = (18, 14),
			["Chicago"] = (15, 15),
			["Houston"] = (13, 20),
			["Los Angeles"] = (7, 18),
			["Seattle"] = (6, 12),
			["Denver"] = (11, 16),
			["Tokyo"] = (71, 18),
			["Seoul"] = (69, 17),
			["Shanghai"] = (67, 20),
			["Chungking"] = (64, 21),
			["Canton"] = (66, 22),
			["Mukden"] = (68, 15),
			["Hanoi"] = (64, 23),
			["Bombay"] = (58, 24),
			["Calcutta"] = (61, 23),
			["Madras"] = (58, 26),
			["Damascus"] = (49, 18),
			["Baghdad"] = (51, 19),
			["Algiers"] = (37, 18),
			["Khartoum"] = (47, 25),
			["Benghazi"] = (43, 20),
			["Mecca"] = (50, 23),
			["Ottawa"] = (18, 12),
			["Vancouver"] = (6, 10),
			["Sydney"] = (73, 41),
			["Perth"] = (67, 40),
			["Singapore"] = (64, 29),
			["Nairobi"] = (49, 31),
		};

		public const string Mediterranean = @"
................................................................................
...fgfgf..fffffff........ffffffrrrssfsfffgsgfgfggfgfffgfpgppgpppppgppppppggggp..
...gsfff...fsfssfgf....s.fgggsgfgrrfgffffssfgfgfffgfgfgfgpppppppggpppppppppggg..
..gfggf...sfffggfff....rfffsffffsfrrsffssfsfggfffggffgggpgpgpgpgpppgppppggpppp..
..gf......ffgffsfg....frrrfssfsgssfrrgfgssffffggfffgffffppppgpppgpppgpppgppppp..
..........sfgsgsfs..ggffsrrfssfggsfgrrfsgffgfgfffggfffgfpgppgpggpgpgpppppppgpp..
..........fs.......sfgfsffrrfssgssfsfrffgsfffggfgffgffffppggrrgppggppppppppppp..
...................sgfgfgffrgsgsgfgfsrrgsfsggffgffffffgfpgppprrppgpppppgppgppp..
..............f..rsfgffsfffrgfffffffggffsgsgfffgffggfggggppgpgrrrpppgppppppppp..
..............gggrrrrpfggpgrpffffffpfggpggffgmmgffpfggrppppppggprrppppppgppppg..
..........gpgfpgggggrrpggfgrrfffffpgrrrgfgfffgmmmmffpfrrrpppppppprrppggppppppp..
..........fpgggggfgfgrrfgpggrpfrrrrrrfrrrrrrfpfggmmmpgpprrppgpgppprrggppgpgppg..
.............grrrrrrpffgggfgrffffpffgppfpffrrfpfffpmmffgprrgppppprrgppppgppgpp..
..............ggggprrpfpgffgffppmmmmpgpfpfffrgpgfpgpmpffpgrrpgprrrppppp..ggpgp..
..............fgppfprrrprrpgmmmmmfgfpfgffpffrgfgpppfmgggppprr..gpgpg....gggppp..
...............pgggfggrrrgmmmfpgpgfffmmgpfpfrffgpfgpmgpfggpp.....gp....gpppppg..
...............pghggghhrggmrrrrrghg.hpmmfgfgrrrpfgffpfffpprg....gpgpp.gppggpgp..
...............rrghhhpgrhhmgghgrrrh...gmggfffgrrrffppfggrrr......gf....fffpfgg..
...............prgghghgrggmph.hhggp...hhgmmfgppfrrrrrgrrrf..............pggppg..
...............grrgpghgrppmh...hhggh...fghmmhhgpphpfrrrffg................gggg..
....pgghhhhhhppmhrpppp..pg......hhhph....ggmffgpfhfffffhp..................mmm..
....fgfphgpprrgmmmmmp...........hhrpg......gmfgphhpfmghpf...................fp..
....ppghppghhrrhhpphp........h....rhmh......mfhhghgffgpff....................p..
....gpfphgghhprrppppp........p.....gphgg.....mmpgpphphphp......hphph.........p..
....ppfpphpphphrrrp.................ghhhf....gmhphpfgpppp..hg.phhphghpp.....gg..
....fgpppppghghhpr...........hh.......ghfhf..hmmfpf....p...hhpgphhhhmmgmmmggpg..
....fgfghrrhgppph............hh........hg.g..fgmp........hppppgppgggpphgphpphp..
...fgrrrrrphpphg....h........gh.........g.....gmhh.....gphpggppphpghpgpgggpgpp..
...ffgpgphghghpp.............g..........f......mff....hggpppphhpgpphhghggpghpp..
...fpgpphhhgpppp........................h......hgfgg...pghphhppppphpghpmrrmmmm..
....fgfppprhhggp...................ppph...........gf....hpphphgpgpppmmgmrgppph..
....ggpprrrhppg....................gghp.........pg......hhhgphpgmmmmhgpprpprrd..
.......rrppmhp............pp.hgg.....hg.........pg......gphpgmgmgpgppppdrppprr..
........pp........ghhpgphpphgpgg.........................g.pp..pgh...ppprppppr..
................gpphhhhgpphpgphg.....................................ppprrddpr..
........p......ppppppmmmmmmhgpphp..................gfp..............hpddprrdpd..
.......hhphppphppmhmmmpggpgppggp...............................gpg...gdpddrrdd..
.......hppppphphhhppgphghphphpgp....................................gmdddpdrrr..
......phhppppmhhpggphgpppppphghg....................................ppdpdddddr..
....pddddddmmmpddppdpdpddpddppddd...................................pgdddpdddp..
....dppdpmmmdpdddpddddddpdpddddppdppd..........gg..................hhpddddddpp..
...ddddddmddddddddddddddddddddddddddddd.......gppp.................pggdpdddddd..
...dddmmmdddddddddddddddddddddddddddddd......dddddddd..............pghpdddpddd..
..ddddddddddddddddddddddddddddddddddddddd.....ddddddddddd...rdr...ppphddddddpd..
..ddddddddddddddddddddddddddddddddddddddddd..dddddddddddddddrrrdddgppgpdpddddp..
...ddddddddddddddddddddddddddddddddddddddddddddddddddddddddddrrdddpghgdddpddpd..
..dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddrddddhppppddddddp..
..dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddrddddphpgdpddddpd..
..dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddrdd.mppgpdddddddd..
................................................................................";

		public static readonly Dictionary<string, (int X, int Y)> MediterraneanPlaces = new()
		{
			["Rome"] = (34, 22),
			["Carthage"] = (31, 32),
			["Capua"] = (37, 24),
			["Tarentum"] = (41, 25),
			["Ariminum"] = (34, 19),
			["Pisae"] = (31, 19),
			["Brundisium"] = (39, 24),
			["Syracuse"] = (38, 32),
			["Lilybaeum"] = (35, 30),
			["Panormus"] = (37, 30),
			["Caralis"] = (29, 28),
			["Aleria"] = (29, 22),
			["Hippo Regius"] = (27, 32),
			["Leptis Magna"] = (37, 41),
			["Thapsus"] = (32, 35),
			["Cirta"] = (24, 33),
			["Icosium"] = (20, 33),
			["Tingis"] = (8, 35),
			["Gades"] = (7, 32),
			["Malaca"] = (10, 32),
			["New Carthage"] = (14, 30),
			["Ebusus"] = (20, 27),
			["Pella"] = (49, 25),
			["Athens"] = (50, 30),
			["Corinth"] = (48, 31),
			["Byzantium"] = (59, 24),
			["Epidamnus"] = (45, 24),
			["Ephesus"] = (56, 30),
			["Knossos"] = (52, 35),
			["Pergamon"] = (56, 28),
			["Philippi"] = (52, 24),
			["Alexandria"] = (60, 43),
			["Memphis"] = (61, 46),
			["Pelusium"] = (63, 44),
			["Cyrene"] = (48, 40),
			["Jerusalem"] = (67, 42),
			["Tyre"] = (68, 39),
			["Salamis"] = (64, 36),
			["Ptolemais"] = (59, 47),
			["Paraetonium"] = (55, 43),
			["Antioch"] = (69, 33),
			["Sardis"] = (59, 29),
			["Tarsus"] = (66, 32),
			["Dura Europos"] = (75, 36),
			["Edessa"] = (72, 32),
			["Palmyra"] = (72, 37),
			["Ancyra"] = (64, 26),
			["Nisibis"] = (76, 32),
			["Lutetia"] = (20, 9),
			["Lugdunum"] = (23, 15),
			["Burdigala"] = (15, 17),
			["Massilia"] = (24, 20),
			["Mediolanum"] = (29, 16),
			["Tolosa"] = (18, 20),
			["Gergovia"] = (20, 15),
			["Cenabum"] = (18, 12),
			["Bibracte"] = (23, 12),
			["Vindobona"] = (39, 11),
		};

		public const string Islands = @"
aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa
................................................................................
................................................................................
................................................................................
...........................fgg..................................................
............p..............gg...................................................
...........pgh..................................................................
..........ghhhhhhhhmm.......ggg.................................................
..........ghmhgghhhhfh.....ggggg...............................fgg..............
.........ggghhghhhfffff....ggggg................p..............gg...............
.........gggggghhgfffgg...ggggff...............pgh..............................
.........gppgppppgggggggg.ggfffff.............ghhhhhhhhmm.......ggg.............
........gpdpppdppgggpggffggffffff.............ghmhgghhhhfh.....ggggg............
.......ggpdpppddppggppggfffffffff............ggghhghhhfffff....ggggg............
......fgppdpgphdppgggpggffffffffgg...........gggggghhgfffgg...ggggff............
.....ffggpppphhppgggggggffffffffggg..........gppgppppgggggggg.ggfffff...........
....ffgggpppphhhgggffggffffffffffgg.........gpdpppdppgggpggffggffffff...........
....ggggggpppggggggffffffffffffgggg........ggpdpppddppggppggfffffffff...........
....ggggggpppggggggfffffffffffgggg........fgppdpgphdppgggpggffffffffgg..........
.....ggghgppgggggggfffffhhhhhgfgg........ffggpppphhppgggggggffffffffggg.........
.....gghhhhggggggrgggggfhmmmmgfgg.......ffgggpppphhhgggffggffffffffffgg.........
.....ffgghhggrrrrrggggghhhhhhffgg.......ggggggpppggggggffffffffffffgggg.........
....ffffghhrrrgggpprgghhhhfhhfffg.......ggggggpppggggggfffffffffffgggg..........
....ffhhrrrrpgggggprrphhhhfffffff........ggghgppgggggggfffffhhhhhgfgg...........
....hhrrrhhhpgggghrrrrrrmhhfffghh........gghhhhggggggrgggggfhmmmmgfgg...........
.....rrhhhhhppggphmrmhhrrrrrgghhmhf......ffgghhggrrrrrggggghhhhhhffgg...........
.....mmhghhddpgpphmrrhghmhhrrrhhmhff....ffffghhrrrgggpprgghhhhfhhfffg...........
....hhhhhhhddddddhmmrhhhhhhpprrhhgfg....ffhhrrrrpgggggprrphhhhfffffff...........
....ffghhhddpddddhmmrmhhhhhppgrrrrfg....hhrrrhhhpgggghrrrrrrmhhfffghh...........
....fffghhdddddddhmmrhdpphhhgggggrrr.....rrhhhhhppggphmrmhhrrrrrgghhmhf.........
.....fffhhpppddpphmhrrppphhhggggggg......mmhghhddpgpphmrrhghmhhrrrhhmhff........
.........ggggggpphhhgrrppphhgggg........hhhhhhhddddddhmmrhhhhhhpprrhhgfg........
.........ffffgggphhhghrhppppggg.........ffghhhddpddddhmmrmhhhhhppgrrrrfg........
.........fffffggphhhhhrrpppggg..........fffghhdddddddhmmrhdpphhhgggggrrr........
.........fgfffggghhhhhgrrppggg...........fffhhpppddpphmhrrppphhhggggggg.........
..........ggggggghhhhggprpppg................ggggggpphhhgrrppphhgggg............
..........ggggggffhfggggrpp..................ffffgggphhhghrhppppggg.............
..........ggggggfh...........................fffffggphhhhhrrpppggg..............
..........gggggg.............................fgfffggghhhhhgrrppggg..............
...........ggggf..h...........................ggggggghhhhggprpppg...............
............gfff.ggg..........................ggggggffhfggggrpp.................
..................g...........................ggggggfh..........................
..............................................gggggg............................
...............................................ggggf..h.........................
................................................gfff.ggg........................
......................................................g.........................
................................................................................
................................................................................
................................................................................
aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

		public static readonly Dictionary<string, (int X, int Y)> IslandsPlaces = new()
		{
			["West"] = (20, 23),
			["East"] = (56, 27),
		};

		public const string Persia = @"
................................................................................
..pfgfgpgggppppppppprgppppgrpppppgppppgppdpdppdddpddpdddppdddpddpddddddpdhpddm..
..ppgpfffpfpgpggppprrpppppprppppppppppgpdddddpddpdpddddppdpdpdddddddpdpddddhdm..
..pggpgppgggpppppgrrppppppprpppppppppppdpdddddppdpddpdddddpdppddpdpdpdddpdppmd..
..gfpggpfpgppppgp.rgggp...gpgppppppppppdp....ddpdpdpdppdppddpdddddpdpddpm.hpdm..
..fgffgggfggpgpp....pp....ppgppgpppgpppp.....ppddpdpddddrpddppdpppdpddpd.ddhmp..
..rpfpggpgpgggp....ppp...gpgpppppppgpg.......ddddpddddpdrrrddpppdddpddddphhppp..
..rrrgggffpprrr.....gg...ppppppgpppppg.....pddddddddpppdpprrrpddppddpppdhmpppm..
..gfrrrrpgrrrp............pgpgpggpppp.....dddddppddddddddpddrrpddpddpdddhdhhmd..
..gggpgrrrrggf..............phfhfpgpgp.....pdddddddpdddddddpdrrpdddpddddppmhdm..
..gpgggggfppf................mmmmpggpp.....dpddpddpdrrpdpddppdrddpddpddppdddhd..
..hghpphmpppf.................hpmmmmmg......ddddddddprpppdppddrrddpddpdddmmhdp..
..mgppgghhggh.................phpgppmpp......dpdddddprrddpdddddrrddppdpdpdhp.h..
..mmggggppggh.....hghpr........gghpgpgpp......pdppdpddrrddddddddrpdddddpdhmhdm..
..hmppggggpgp..g.pghprrgp....ppphpgggppd.......dddpddpdrdddddpddrrrrrrddmmpmph..
..pmpggg...g..gpphpgrrppphphgphpppppgppdd....dpdpdpddddrrddpdpdpdppdppmmmhdhpm..
..gmgh.......phgggprrgghhhpppghppggpgggpd....ddpppddpppprrdddddpddpdpmmdmdhdmh..
...pmg.....hpghgphgrhhppgpgpgpphhgpppppph.....dpdpppppdpdrpppdppdddpmppphmhdmh..
....gpg...gghhpphpppgpppgpprhggpppggppgp......pppdpddddpdrrddpppppdddddddddphp..
....gphg...hhpppphgphhhppmrrmmmgppppgpgd......pdpdpddpdppdrrppppdpppdppdpmpmdm..
............gpphphghppmggmrghrrhpggpgpgh......dpdddppdpddpprrdpppdpdpdppdpdpdd..
.....ph.....pppgpmmmmmmpghrppprpgpmmgpgdh.....pppppdpppdppddrrrrrdppddpdmdhmmm..
.....h.......phhgmgphpghhhrphprrhppmppppdd...ddpddpdppdpdpdppdpprrpddpddpphmdd..
............g..p..phh..gpgrppgprgppmmgpddmmmmmhpddddhpdhdpppdddpphhpmmmmmhdhdh..
.......................ppprrppprrggppppppdhhphphhdddddddhpdpdhdhhmmmmddpmmmpph..
.......gghp.......php..pppprrpgprpppmmgppdddhhhddpdhhdpddddpmmmmmmdppdhhmpmmmd..
...................g...hhppprrggrrgppmphdppddhpdpdddhphdhhpmmphddhphddrhphmddd..
.......................mgdppdrrrprdpdmmpphdddddpdpdddddhdhpphphdhpddhrrdddmmph..
......................gphddddddrrrrdddmmphpddpddhhhddhhhhdphhhpphhdpgrgdgpffpg..
......................hppppdpdpprrrrpppmddhdphdphddphdddpdddppdddphgrrppggffpf..
...ddd................phpppppdppdrrrdppdmdhddhhdhpdddddhhhhpdddpddpdrgppppppfg..
...dddddd.............hphdpdpppdddrrrdpdmmppddddddddppdhhddhhdphddhgrgpdgprfpp..
...ddddddddd....rr...ghgpppdpdhddhdrrrphdmmddddpdhpdpdpdddddddhdphhprdgprrrpfp..
...dddddddddddddrrddddddddddddddddddrrdddpmdpddpdpphppdhdhdhpdpdphdrrggrrgpgfg..
..ddddddddddddddrrdddddddddddddddddddrrddppmddddhddddddpphpdddpphhdrgrrrfppgpp..
..ddddddddddddddrrddddddddddddddddddddd...ddddddhhdddddddhhdddddhdprrrpppfgpfr..
..ddddddddddddddrdddddddddddddddddddddd...dddhddhdddddddddddhhdhhhdrrpppgpfgpr..
..ddddddddddddddrdddmdddddddddddddddddd....dddhddhddddddhddddhdhdprrpppdgffpfg..
..ddddddddddddddrddddddddddddddddddddddd...dddddddhhhdddddddddhhhdrgpdppgpgffp..
..ddddddddddddddrrdd..dddddddddddddddddd....dhdddddhddddhdhddhdphprpggpgpppggg..
..dddddddddddddddrdd...dddddddddddddddddd....ddddhdhdhdhdhddhhddhrrdgpppfffppf..
..dddddddddddddddrrdd..dddddddddddddddddd.........dddddddhdddhhdprdgpgddppfgpg..
..ddddddddddddddddrdd...ddddddddddddddddd..........hdddhddhdhhddprdgpgdppgpgpf..
..ddddddddddddddddrdd...dddddddddddddddddhh.....dd...hddddddddddrrhdggpppppppp..
..ddddddddddddddddrddd...ddddddddddddddddhd.....hd.............drdpppgpgfffpgf..
..ddddddddddddddddrddd...dddddddddddddddddd....hdd.............drpdppdpppppgpp..
..ddddddddddddddddrdddd...dddddddddddddddddddddhdhh.............rddgdpppgggfpp..
..ddddddddddddddddrdddd....ddddddddddddddddhdhddhhdhd............hpdddppgpfggg..
..dddddddddddddddrrdddd....ddddddddddddddddddhddddddh.............dpppgppppggf..
................................................................................";

		public static readonly Dictionary<string, (int X, int Y)> PersiaPlaces = new()
		{
			["Pella"] = (5, 15),
			["Athens"] = (7, 19),
			["Sparta"] = (5, 22),
			["Larissa"] = (5, 17),
			["Byzantium"] = (12, 14),
			["Philippi"] = (8, 14),
			["Epidamnus"] = (2, 14),
			["Sardis"] = (13, 19),
			["Ephesus"] = (12, 21),
			["Gordium"] = (18, 17),
			["Tarsus"] = (21, 22),
			["Tyre"] = (22, 28),
			["Damascus"] = (24, 28),
			["Trapezus"] = (28, 15),
			["Arbela"] = (33, 23),
			["Babylon"] = (34, 30),
			["Susa"] = (39, 31),
			["Ecbatana"] = (39, 26),
			["Persepolis"] = (45, 35),
			["Rhagae"] = (43, 24),
			["Hecatompylos"] = (47, 24),
			["Artacoana"] = (57, 27),
			["Bactra"] = (63, 22),
			["Maracanda"] = (63, 17),
			["Pura"] = (55, 40),
			["Kapisa"] = (66, 26),
			["Memphis"] = (16, 35),
			["Thebes"] = (18, 43),
			["Sais"] = (16, 33),
			["Pelusium"] = (18, 33),
			["Siwa"] = (9, 36),
			["Elephantine"] = (19, 46),
			["Kamenka"] = (21, 2),
			["Tanais"] = (27, 3),
			["Neapolis"] = (20, 7),
			["Tyras"] = (15, 5),
			["Phanagoria"] = (25, 6),
			["Taxila"] = (70, 28),
			["Sagala"] = (73, 30),
			["Hastinapura"] = (77, 36),
			["Multan"] = (69, 34),
			["Pattala"] = (64, 43),
			["Mathura"] = (76, 39),
		};

		public const string Steppe = @"
................................................................................
..gfgf..gffff.fffgfgffffffgffhfffffffftfftffffftttttffffffffffftftffffffffffft..
..ffffg..f..ffffgfffgfgffffgfhffftffrfftftffffftffffftfffffffffftfffftttttftff..
..ffff....fffgffggffffggfggfggtfffffrrffftttffffftfffftffftftffffftfftffftttf...
...fff....fgfffffgffgfffgffffhffttftfrrffftffftfftffffffffffffftffffftfftfft....
...gff..fggfggffgrrrrrppppgppgffpppfffrfffpfffpfpffffpfffpfpffpfffpfftfftff.....
...g....gfggfgggfgggfrrrppppphfffffppfrrppppfppffffffpffffffffpffhhttfffft......
.......gggfgfgfgffffgfrrppppphfpfffpfffrrpffffpfpfffppffffpfpffpffftfhthft......
..fgfggffgfgfgggfggfgfrpggppphpfffpffffprrffffpfffffpfpffppfffffffpfffttffff....
..fgrgfffggffrgfggfgfgrggpppphpppppggpppprrpgpppppgpgppgpgppppppggggfgghhhfrrg..
..gfrrgggfgffrrgffrfggrppgggppppgppppppppprrpgpppppphghhppgppprrpgggffghggrrgg..
..gggrgggggfggrfggrgggrppppppppgpppgppppppggpmppppppppgprpppprrrrrrrpfggfrrg.h..
..ggffgfmggpgprpggrppprppgppppppppgpppggpppgpmgmppgpgpprrhprrrgphpfrrrrrrrhg.g..
..rrrrrgffggpprgpprgggrpppgppppgpppggppgppppgpgmmppppprrgprrpppphgffgghrrfgh....
..mmggrrrgmgpprppprppgrrpppggppppppppprrppppppgpmmpgppppgpgppppgggpgphggghh..g..
..gggggfrrmpd..d..ddppdr..ppppprrpppppprrdppppdppmppdppppppppdpghgpggfhhhgg.....
..g.gggggrrrr..p.pppppp..pdpdddprrddpdpprrpdpdppddpdpdppddpppdpppppppfghhf...h..
..pp.hpgghhp.......mmgp..dddprppprrpppppprppmpdpdpppdppppddpdddpgpgpggggh....g..
..hp..pphhhg........mmm...ppprrpddrppdppmmmpmdppdppdpddppdpdpdppgpppghg.....fg..
...pp..ghhhg..pph...hpmd...dddrpdprrdpmmpppppppppdpppdddpppdpdpgggpggg..........
....pp.gph...hpppphgggpp..pddprrdpprrmmdppppddpddpdddddppgrgpgggg.ppgg......g...
.....h..g..ghhhhhphghgpd...pppprrpdpdpppdppddppddddddddgprrpgpgg....p.......g...
........gg.pgghhhgrppggp...ppdpdrrdpdpppppppddpdddddmpprrrrpggpp....gf.....gg...
....g...h...ggppghrrhpgpp..pdddpdrrrdpphhmdhdmhhmmmdhdrrpprrggrrrg..gg.....gg...
................ppprppmdddmdphhpddhpmmmhmhhddhhhmhhhdddgpggrrrrpp...ph....gg....
..........p...p.ppprrgpmhhpphdhpppmmmpmmhhhhmhhhhhmhhgggpggrrggg....g..hggf.....
................pppprrgmhddddpddhhddgppmmhhdhhmmmmmdmgggggpgpgppp.....hgg.......
..pg....g.......ggppgrpmmpppppphddhprrghmmdhmmmdmmhhdgggpgggggggp.....h.........
..pgp..hpgd.....dddphrrdmmddhddhppdprpphmmhhhdhhhhdddggggggggpprr...............
..pghgggphdddddddpddddrrdmdddpphpdpprppdmmmdddmhhhhhmgpggpggrrrrp...............
..pghgpghgdddrdddddddddd.pdpppdpppprrppprpmmmgppghhhdhrrrrrrrpggpg..............
..pgpgpppgdddrdddddpdddp.dddddphddhrddpprrggmmmmmmmmmhggpgggppggp...............
..pgghpghpdddrd.dddddddp..dpdddddhdrpppgprrggpppgdhhhhgggggggghgg...............
..hgghhgpgdddrr..dpddpddd....dddppprdpdgpprrrgpggdmmmhgggggggpgp................
..hpgggggpddddrd.ddddpddd..p......rrdpppgggprrpgghhdmgppgpgpgggg................
..pppghghgddddrd..dpdpddddddd......pdppggggpgrrgpdhmmgggrrggggp..p..............
..pghpphggddddrd..pdddppdpddpd......ppppggggggrrpjgjjjjjgrrrrg..................
..hhgpgghgddddddd.dpdddpdddddd......pppgggggpp..pjjgjjjggjgj....................
..ggghpgphddddddd..dpdpdddppdp........dpppgpgp...gjjjjggj.......................
..hhphphphddddddd..dpddddddpd........ppgggppg....jgjgrrgg.g.....................
..hgghgppgdddddddp..ddpdpppp..........hppgpg......jjjjrjg.j......j..............
..ggggpgpgdddddddp..ddpddpd...........hgggg.......jjgjrrj........j..............
..hgpphhhpddddddddd.dddddd............hhpgg.......g.jjjrjg.......g..............
..pgpphhppddddddddp..dddd.............phpp..........jggrrj.......j..............
..pggpppgpdddddddpdd.ddp...............hgp..........jjjgrj.......j..............
..ppgpphhgdddddddddd...................hpg..........j.jjrjg......g..............
..pggpggphddddddddddd..................ggg..........g..jrj.........j............
..gpghghhgddddddddppd.pdd..............ggg..........j..jrj........j.............
..hgghpppgddddddddddddddd...............g...........g...r.........j.............
................................................................................";

		public static readonly Dictionary<string, (int X, int Y)> SteppePlaces = new()
		{
			["Karakorum"] = (54, 14),
			["Avarga"] = (58, 14),
			["Chinqai"] = (50, 15),
			["Besh-Baliq"] = (46, 17),
			["Almaliq"] = (42, 17),
			["Kerulen"] = (61, 13),
			["Zhongdu"] = (62, 20),
			["Kaifeng"] = (61, 25),
			["Linan"] = (64, 29),
			["Jingzhao"] = (58, 26),
			["Chengdu"] = (55, 29),
			["Guangzhou"] = (60, 36),
			["Quanzhou"] = (63, 34),
			["Ezhou"] = (61, 29),
			["Liaoyang"] = (66, 19),
			["Datong"] = (60, 20),
			["Yidu"] = (63, 23),
			["Gurganj"] = (29, 18),
			["Samarkand"] = (34, 21),
			["Merv"] = (31, 22),
			["Nishapur"] = (29, 24),
			["Herat"] = (31, 26),
			["Otrar"] = (35, 18),
			["Isfahan"] = (25, 27),
			["Ghazni"] = (34, 27),
			["Tabriz"] = (23, 22),
			["Delhi"] = (40, 31),
			["Lahore"] = (38, 28),
			["Multan"] = (36, 29),
			["Ajmer"] = (38, 33),
			["Lakhnauti"] = (46, 34),
			["Varanasi"] = (43, 33),
			["Uch"] = (35, 32),
			["Vladimir"] = (19, 6),
			["Novgorod"] = (13, 4),
			["Kiev"] = (13, 11),
			["Smolensk"] = (14, 7),
			["Ryazan"] = (19, 8),
			["Chernigov"] = (15, 9),
			["Halych"] = (10, 12),
			["Nuremberg"] = (2, 12),
			["Vienna"] = (5, 13),
			["Prague"] = (4, 11),
			["Magdeburg"] = (2, 9),
			["Milan"] = (2, 15),
			["Rome"] = (3, 19),
			["Breslau"] = (6, 10),
		};

		public const string Atlantic = @"
................................................................................
..ttttffttffttt........tttt............ft..........................fffffhhff....
..ttttftfftftf.........tfttt.tt....................................fhffffhffh...
..ttttftttttfft........ttttttff............................ff...........ffh.....
..fhhfhhhphhhpffff......fffftfff...........................gg........gg..gf.....
..pffhphffhfhptffffft..tftttftfff........................g.fgg.......fgg........
..mffhhhppff.ffftfftt.ftffftffffff......................gf..fff......gggggfgfg..
..mfppfhhhfhhpffftftf..ttftfffffff......................gf..fgff..rrfgggfggggg..
..mffphppfhfphftttfttffffffffftff................................ggrrgfgfggggg..
..mmhhhfffffhfftftfffftffftfff...fff..........................frrfgggfgggggggg..
..hmppphppppgpfff..gggggfggggg...fgg........................ggrgrrfggggrrrrrrr..
..hmmprrrpppgprgfffgfggfgrrfgf................................rrrrrgmmmmmggpgg..
..hpppfprrrppprrfg.f..frrrggfgg...............................ppghrgpgpp..gfgf..
..ppfmpppprrrgfrgf.gggfrgfg.............................pppppgmghhrh..hpg..hph..
..fhfmmfpppprrrrgfggg.fghfg.............................hpggpgrgh....h..pg...p..
..pffpmmpppppprrrfffgfffh...............................ggpgphr......g...hgp.g..
..pppdpmdpggpggrrgfgrrhhg.......................p.......rrrrpgg...........gp....
..pddpdpdpppppgfrrrrrgff................................pphhpp...........g......
..phphdmrpppppffrggfhfgg........................................phpphph.........
..pddhphrpgpgpggrggffgg...................................phpphhhhppppp.........
..hhdpdhrpgpgpfgrgfgfg..................................phhhhhhhphpphhpddp......
...h.dddrrrpppggrgggg...................................dddddddddddddddddddddd..
....h.gdpgrrr........j..............................d.dddddddddddddddddddddddd..
.....p.dgghdr........................................ddddddddddddddddddddddddd..
........dhhpg.........g.............................dddddddddddddddddddddddddd..
.........dhdp...gg....gg............................dddddddddddddddddddddddddd..
...........dhgpggg.....j..gg.g......................dddddddddddddddddddddddddd..
..............phggjg................................ppppdppprrrrppppppppdpdpdd..
.................jjg................................ddpdpdprrpdrrrrpppppdpdppd..
...................jgg..jgjjjgjg.....................pgpppprpgpgpprppppppppppp..
.....................jjjmmgjprrrp.....................gpggpppgpppgrrppppppgppp..
.......................jmjjjjsjjssjj....................jgj..j.....rjgjgjjjjjj..
.......................mmsjjjjjjjsjsj.................................gjgggjjg..
......................jmsjjjjjjjjjjsrr................................jjjjjrrr..
......................jsmrrrrrrrrrrrrsjpggp...........................gjjrrrjg..
.....................jjjsrjjjjjjjjjjjjjpgpppg...........................rrjjjj..
......................jsmjjjjjjjjssjjjjgpgppgg...........................gggpp..
.......................ssmjjssjjjjjjjjjpppppp............................pppgp..
........................ppmdpphppppppppppppp.............................gpppp..
........................hhmmhppgpppppppppppp............................gpgppg..
...........................mpddpppprrpppppp.............................pgpggp..
...........................pmdhpggrrgpgphpp..............................ppddd..
...........................hpphpgprpppgpp.................................dddp..
...........................gmggggrrpggg...................................dpdp..
...........................mmggggrpggg.....................................pdd..
..........................gmgpggprggg.......................................dd..
..........................pmpggprrgp........................................dd..
..........................gmgggggg..............................................
.........................hhpphpppp..............................................
................................................................................";

		public static readonly Dictionary<string, (int X, int Y)> AtlanticPlaces = new()
		{
			["Toledo"] = (59, 15),
			["Seville"] = (58, 17),
			["Barcelona"] = (64, 14),
			["Burgos"] = (60, 13),
			["Valencia"] = (62, 16),
			["Santo Domingo"] = (27, 26),
			["Lisbon"] = (56, 16),
			["Porto"] = (56, 14),
			["Ceuta"] = (58, 19),
			["Elmina"] = (61, 31),
			["London"] = (62, 7),
			["York"] = (61, 5),
			["Bristol"] = (60, 7),
			["Dublin"] = (57, 6),
			["Paris"] = (64, 9),
			["Lyon"] = (66, 11),
			["Bordeaux"] = (63, 12),
			["Brest"] = (60, 10),
			["Marseille"] = (67, 13),
			["Reims"] = (66, 9),
			["Tenochtitlan"] = (11, 25),
			["Huaxyacac"] = (13, 26),
			["Tochpan"] = (12, 23),
			["Xoconochco"] = (15, 27),
			["Zacatula"] = (9, 25),
			["Chichen Itza"] = (17, 25),
			["Cusco"] = (25, 38),
			["Quito"] = (22, 33),
			["Chan Chan"] = (22, 36),
			["Pachacamac"] = (25, 36),
			["Tumebamba"] = (24, 33),
			["Chucuito"] = (28, 39),
			["Samaipata"] = (30, 40),
			["Copiapo"] = (27, 43),
		};
	}
}

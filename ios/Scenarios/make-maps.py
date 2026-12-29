#!/usr/bin/env python3
"""
Draws the maps of the scenarios, and writes them to src/Game/Scenarios/ScenarioMaps.cs. The large Earth goes to src/Game/Expanded/EarthMap.cs.

The coastlines are from Natural Earth (public domain, naturalearthdata.com), everything else is defined here.
Usage: make-maps.py <folder with ne_50m_land.geojson and ne_50m_lakes.geojson> [preview folder]
"""
import json, math, random, sys, zlib, struct, os

W, H = 80, 50
folder = sys.argv[1]
WATER = '.'
# In the order of TerrainTypeEnum
LETTERS = 'dpgfhmtasj.r'
COLORS = dict(zip(LETTERS, [(230,215,120),(200,170,90),(90,170,60),(30,100,40),(150,120,80),(110,100,100),(170,180,160),(245,245,250),(70,110,90),(20,130,70),(30,60,150),(70,140,230)]))


def read_rings(name, keep=lambda p: True):
    rings = []
    for feature in json.load(open(os.path.join(folder, name)))['features']:
        if not keep(feature['properties']):
            continue
        geometry = feature['geometry']
        for polygon in ([geometry['coordinates']] if geometry['type'] == 'Polygon' else geometry['coordinates']):
            rings += polygon
    return rings


LAND = read_rings('ne_50m_land.geojson')
LAKES = read_rings('ne_50m_lakes.geojson', lambda p: p.get('scalerank', 9) <= 1)


def crossings(rings, lat):
    result = []
    for ring in rings:
        for (x1, y1, *_), (x2, y2, *_) in zip(ring, ring[1:]):
            if (y1 > lat) != (y2 > lat):
                result.append(x1 + (lat - y1) * (x2 - x1) / (y2 - y1))
    return sorted(result)


class Scale:
    """Cells to degrees, in sections of different size"""
    def __init__(self, points):
        self.points = points

    def degree(self, cell):
        for (c1, d1), (c2, d2) in zip(self.points, self.points[1:]):
            if cell <= c2:
                break
        return d1 + (cell - c1) * (d2 - d1) / (c2 - c1)

    def cell(self, degree):
        for (c1, d1), (c2, d2) in zip(self.points, self.points[1:]):
            if min(d1, d2) <= degree <= max(d1, d2):
                break
        return c1 + (degree - d1) * (c2 - c1) / (d2 - d1)


class Map:
    def __init__(self, name, lon, lat, threshold):
        self.name, self.lon, self.lat = name, lon, lat
        self.cells = [[WATER] * W for _ in range(H)]
        self.random = random.Random(name)
        self.places = {}
        # Other lists of places on the same map
        self.more = {}
        self.noise = [[self.random.random() for _ in range(W)] for _ in range(H)]
        n = 4
        for y in range(1, H - 1):
            share = [0] * W
            for sy in range(n):
                latitude = lat.degree(y + (sy + .5) / n)
                land, lakes = crossings(LAND, latitude), crossings(LAKES, latitude)
                for x in range(W):
                    for sx in range(n):
                        longitude = lon.degree(x + (sx + .5) / n)
                        longitude -= 360 if longitude > 180 else 0
                        if sum(c < longitude for c in land) % 2 and not sum(c < longitude for c in lakes) % 2:
                            share[x] += 1
            for x in range(W):
                if share[x] / n / n >= threshold:
                    self.cells[y][x] = 'l'

    def position(self, lat, lon):
        if lon < self.lon.points[0][1]:
            lon += 360
        return self.lon.cell(lon), self.lat.cell(lat)

    def path(self, points):
        """The cells below a line, each one touches the next one with a side"""
        cells = []
        positions = [self.position(*p) for p in points]
        for (x1, y1), (x2, y2) in zip(positions, positions[1:]):
            steps = max(1, int(max(abs(x2 - x1), abs(y2 - y1)) * 8))
            for i in range(steps + 1):
                cell = (int(x1 + (x2 - x1) * i / steps) % W, int(y1 + (y2 - y1) * i / steps))
                if cells and cell != cells[-1] and cell[0] != cells[-1][0] and cell[1] != cells[-1][1]:
                    cells.append((cell[0], cells[-1][1]))
                if not cells or cell != cells[-1]:
                    cells.append(cell)
        return [(x, y) for x, y in cells if 0 < y < H - 1]

    def paint(self, points, terrain, land_only=True, share=1.0):
        for x, y in self.path(points):
            if (self.cells[y][x] != WATER or not land_only) and self.noise[y][x] <= share:
                self.cells[y][x] = terrain

    def climate(self, choose):
        for y in range(H):
            for x in range(W):
                if self.cells[y][x] == 'l':
                    lon = self.lon.degree(x + .5)
                    choices = choose(self.lat.degree(y + .5), lon - 360 if lon > 180 else lon)
                    self.cells[y][x] = choices[int(self.noise[y][x] * len(choices))]

    def place(self, names, target=None):
        """City sites: the nearest land cell which isn't too close to another one"""
        used = []
        for name, (lat, lon) in names.items():
            px, py = self.position(lat, lon)
            best = None
            for y in range(2, H - 2):
                for x in range(W):
                    if self.cells[y][x] in (WATER, 'a') or any(max(abs(x - a), abs(y - b)) < 2 for a, b in used):
                        continue
                    cost = math.hypot(x + .5 - px, y + .5 - py) + (1.5 if self.cells[y][x] == 'm' else 0)
                    if best is None or cost < best[0]:
                        best = (cost, x, y)
            if best[0] > 3.2:
                print(f'{self.name}: {name} is {best[0]:.1f} cells away')
            used.append(best[1:])
            (self.places if target is None else target)[name] = best[1:]


NATIONS = {'Romans': (41.9, 12.5), 'Babylonians': (32.5, 44.4), 'Germans': (52, 12), 'Egyptians': (30, 31.2), 'Americans': (39, -77), 'Greeks': (38, 23.7), 'Indians': (28, 78),
           'Russians': (55.7, 37.6), 'Zulus': (-28, 31), 'French': (48.8, 0), 'Aztecs': (19.4, -99), 'Chinese': (35, 113), 'English': (51.5, -1), 'Mongols': (47.9, 104)}


def draw_world(name, lon, lat):
    m = Map(name, lon, lat, .45)
    # Too narrow for the cells, but important
    for line in ([(9.5, -83), (8.6, -80), (8, -77)], [(17, -95), (15, -91), (13, -86), (10, -84)], [(31, 32.6), (30, 33.5)], [(57.5, -4), (54, -2), (51.5, -1)], [(56, 9.5), (54, 9.8)],
                 [(45, 9), (43, 12), (41, 15), (39, 16.5)], [(34, 131), (35, 135), (36.5, 139), (40, 140.5)], [(43, 142.5)] * 2, [(38, 22), (40, 22)], [(37.5, 127), (35.5, 128)],
                 [(4, 101), (2, 103)], [(-37, 175), (-40, 176)], [(-43, 171), (-45, 169)], [(22, -80), (20.5, -76)], [(19, -71)] * 2, [(53, -8)] * 2, [(65, -19)] * 2, [(7, 80.7)] * 2, [(15, 121), (13, 123)], [(8, 125)] * 2, [(-7, 107), (-7.5, 112)]):
        m.paint(line, 'l', False)
    for line in ([(35.9, -13), (35.9, -4), (37.5, 2), (39, 5), (38, 10), (35, 14), (35, 19), (33.5, 26)], [(35, 19), (38, 19), (42, 17.5)], [(35.5, 25), (38.5, 25), (40.5, 27.5), (42.5, 30), (43.5, 34)],
                 [(50, -4), (50, 0), (52.5, 3), (57.5, 4)], [(57.8, 8), (57.8, 11), (55.5, 13), (56, 18), (60, 20)], [(12, 44), (12.5, 50)], [(27, 50.5), (25.5, 56), (24, 60)], [(38, 131), (40, 132)], [(45.7, 141.8)] * 2,
                 [(27, 34.5), (20, 38.5), (14, 42.5), (12, 44)], [(66, -169), (66, -168)], [(3, 99), (1, 104.8), (-4, 107)], [(-10, 142), (-10, 145)], [(23, -81), (24, -79)], [(20, -74)] * 2):
        m.paint(line, WATER, False)

    def choose(lat, lon):
        if lat > 73 or (-60 < lon < -20 and lat > 60): return 'a'
        if lat > 64: return 'fft' if 5 < lon < 45 else 't'
        if lat < -48: return 'hht'
        if lon < -30:                                   # America
            if lat > 57: return 'tttf'
            if lat > 48: return 'ffft' if lon > -95 else 'ffhp'
            if lat > 28:
                if lon > -95: return 'gggfgp' if lat < 45 else 'ffgg'
                if lon > -104: return 'pppg'
                return 'dhdp' if lat < 40 else 'hfpp'
            if lat > 14: return 'hdph' if lon < -92 else 'gjg'
            if lat > 7 and lon < -76: return 'jjg'
            if lat > 5: return 'pgpj'
            if lat > -12: return 'jjjjs' if lon < -48 else 'pgp'
            if lat > -25: return 'pppg' if lon > -62 else 'hdp'
            if lat > -38: return 'ggp'
            return 'php'
        if lon < 60 and lat > 36 and not (lon > 45 and lat < 50):      # Europe
            if lat > 56: return 'fffg' if lon < 32 else 'ffft'
            if lat > 48: return 'gggf' if lon < 22 else 'gpgf'
            if lat > 43: return 'ggpf' if lon < 28 else 'pppg'
            return 'php' if lon < 0 else 'gph'
        if lat > 50: return 'ffft' if lat > 56 else 'fpff'
        if lat > 14 and lon < 36 and lat < 32: return 'dddddd' if lat > 17 else 'dpp'
        if lon < 52 and lat >= 32: return 'pgp'
        if lon < 60 and 12 < lat < 32 and lon > 34: return 'dddp'
        if lon < 52:                                    # Africa
            if lat > 7: return 'ppg'
            if lat > -7 and lon < 31: return 'jjjg'
            if lat > -18: return 'pgp'
            return 'dpd' if lon < 22 else 'pgp'
        if lat < -10:                                   # Australia
            if lon > 160: return 'gh'
            if lon > 146: return 'ggp'
            return 'ppd' if lat < -31 or lat > -16 else 'ddd'
        if lon < 78 and lat > 36: return 'pdpd' if lat < 47 else 'ppg'
        if lon < 68: return 'dhd'
        if lat < 24 and lon > 92: return 'jjg'
        if lat < 31 and lon < 92: return 'ggpp' if lon > 76 else 'pdp'
        if lon < 100: return 'hdhm' if lat < 38 else 'dpd'
        if lat > 41 and lon < 118: return 'dpp'
        if lon > 128: return 'gfg'
        return 'gggp' if lat < 36 else 'ppg'

    m.climate(choose)
    for line, terrain, share in (
            ([(62, -140), (52, -120), (45, -113), (38, -107), (33, -106)], 'm', .9), ([(48, -121), (37, -118.5)], 'h', .8), ([(27, -104), (18, -99)], 'h', .8), ([(44, -73), (35, -83)], 'h', .8),
            ([(8, -74), (0, -78), (-12, -75), (-20, -67), (-35, -70), (-46, -73)], 'm', .95), ([(-20, -44)] * 2, 'h', 1), ([(68, 17), (61, 8)], 'm', .8), ([(46, 7), (47, 13)], 'm', 1), ([(43, 0)] * 2, 'h', 1),
            ([(42, 21)] * 2, 'h', 1), ([(43, 42), (42, 46)], 'm', 1), ([(66, 61), (52, 58)], 'h', .8), ([(32, -6), (35, 4)], 'h', 1), ([(38, 30), (39, 42)], 'h', .7), ([(36, 45), (29, 53)], 'm', .8),
            ([(35, 70), (34, 77), (29, 85), (28, 95)], 'm', 1), ([(40, 70), (42, 78), (48, 88), (52, 98)], 'm', .75), ([(33, 85), (34, 95)], 'm', .6), ([(56, 120), (62, 135), (66, 142)], 'h', .7),
            ([(13, 39), (7, 38)], 'h', 1), ([(-1, 37), (-9, 34)], 'h', .8), ([(-29, 29)] * 2, 'm', 1), ([(-20, 147), (-36, 149)], 'h', .7), ([(20, 76), (13, 76)], 'h', .8)):
        m.paint(line, terrain, True, share)
    for line in ([(4, 32), (15, 32.5), (20, 31.5), (25, 32.7), (31, 31)], [(47, -94), (38, -90.5), (30, -90)], [(39, -80), (37, -89)], [(-4, -73), (-3, -60), (-1, -50)], [(48.5, 11), (47.5, 19), (45, 24), (45, 29)],
                 [(57, 38), (56, 48), (50, 45.5), (46, 48)], [(29, 78), (25.5, 84), (23, 90)], [(33, 72), (25, 68)], [(29, 103), (30, 112), (31.5, 121)], [(37, 103), (40, 109), (35, 111), (37.5, 119)],
                 [(20, 101), (15, 105), (10, 106)], [(-10, 26), (0, 25), (1, 19), (-6, 13)], [(11, -5), (16, -3), (12, 4), (5, 6)], [(38, 39), (34, 43), (30.5, 47.5)], [(-18, -53), (-27, -58), (-34, -59)],
                 [(51, 112), (48, 134), (53, 141)], [(51, 83), (60, 70), (66, 67)], [(56, 93), (66, 87), (70, 84)], [(56, 106), (62, 128), (71, 127)], [(44, -78), (47, -71)], [(-31, 143), (-35, 139)], [(-16, 27), (-18, 36)], [(51, 7), (52, 5)], [(53, 31), (47, 33)]):
        m.paint(line, 'r')
    return m


def dawn_and_war():
    lon = Scale([(0, -169), (6, -125), (28, -35), (32, -12), (52, 45), (73, 145), (80, 191)])
    lat = Scale([(0, 80), (1, 78), (6, 60), (21, 30), (42, -35), (49, -56), (50, -58)])
    m = draw_world('World', lon, lat)
    for y in (0, H - 1):
        m.cells[y] = ['a'] * W
    for _ in range(26):
        m.cells[m.random.choice((0, H - 1))][m.random.randrange(W)] = 't'
    m.place(NATIONS)
    m.place({'London': (51.5, -1), 'Paris': (48.4, .5), 'Berlin': (52.5, 13.4), 'Vienna': (48, 17.5), 'Istanbul': (40.6, 29.5), 'Moscow': (55.7, 37.6), 'Petrograd': (59.9, 30.3),
                     'Washington': (39, -77), 'Tokyo': (35.7, 139.7), 'Munich': (48.5, 9.5), 'Marseille': (43.8, 5), 'Kiev': (50.5, 30.5), 'Edinburgh': (56, -4), 'Cairo': (30, 31.2), 'Baghdad': (33.3, 44.4),
                     'Angora': (39.5, 36), 'Damascus': (34, 37.5), 'New York': (41.5, -73), 'Chicago': (41.9, -88), 'New Orleans': (30, -91), 'Los Angeles': (34, -118), 'Seattle': (47.6, -122), 'Denver': (39.7, -104),
                     'Osaka': (34.3, 133), 'Seoul': (37.5, 127), 'Mukden': (41.8, 123.4), 'Sapporo': (43, 141.5), 'Omsk': (55, 73.4), 'Irkutsk': (52.3, 104.3), 'Vladivostok': (43.5, 132), 'Tashkent': (41.3, 69.2),
                     'Tsaritsyn': (48.7, 44.5), 'Algiers': (36, 3), 'Dakar': (14.7, -16), 'Saigon': (11.5, 106.5), 'Cape Town': (-33, 19), 'Bombay': (19, 73.5), 'Calcutta': (23, 88), 'Delhi': (28.6, 77.2), 'Sydney': (-33.5, 150.5),
                     'Perth': (-31.5, 117), 'Ottawa': (46, -75.7), 'Vancouver': (50.5, -119), 'Lagos': (7, 4), 'Nairobi': (-1.3, 36.8), 'Singapore': (2, 103), 'Windhoek': (-22.5, 17), 'Zanzibar': (-7, 38.5), 'Tsingtao': (36.3, 119),
                     'Peking': (40, 115), 'Mecca': (21.5, 40.5), 'Hanoi': (21, 105.5)})
    m.more['1962'] = {}
    m.place({'Moscow': (55.7, 37.6), 'Washington': (39, -77), 'London': (51.5, -1), 'Paris': (48.4, .5), 'Berlin': (52.5, 13.4), 'Peking': (40, 115), 'Delhi': (28.6, 77.2), 'Cairo': (30, 31.2), 'Leningrad': (59.9, 30.3),
             'Kiev': (50.5, 30.5), 'Warsaw': (52.2, 21), 'Bonn': (49.5, 7.5), 'Budapest': (47, 20), 'Rome': (41.9, 12.5), 'Marseille': (43.8, 5), 'Madrid': (40.4, -3.7), 'Edinburgh': (56, -4), 'Volgograd': (48.7, 44.5), 'Sverdlovsk': (56.8, 60.6),
             'Novosibirsk': (55, 82.9), 'Tashkent': (41.3, 69.2), 'Irkutsk': (52.3, 104.3), 'Vladivostok': (43.5, 132), 'Havana': (22, -79), 'New York': (41.5, -73), 'Chicago': (41.9, -88), 'Houston': (30, -95), 'Los Angeles': (34, -118),
             'Seattle': (47.6, -122), 'Denver': (39.7, -104), 'Tokyo': (35.7, 139.7), 'Seoul': (37.5, 127), 'Shanghai': (31.2, 121.5), 'Chungking': (29.6, 106.5), 'Canton': (23.5, 113), 'Mukden': (41.8, 123.4), 'Hanoi': (21, 105.5),
             'Bombay': (19, 73.5), 'Calcutta': (23, 88), 'Madras': (13, 79.5), 'Damascus': (34, 37.5), 'Baghdad': (33.3, 44.4), 'Algiers': (36, 3), 'Khartoum': (15.6, 32.5), 'Benghazi': (31.5, 20), 'Mecca': (21.5, 40.5), 'Ottawa': (46, -75.7),
             'Vancouver': (50.5, -119), 'Sydney': (-33.5, 150.5), 'Perth': (-31.5, 117), 'Singapore': (2, 103), 'Nairobi': (-1.3, 36.8)}, m.more['1962'])
    return m


def mediterranean():
    m = Map('Mediterranean', Scale([(0, -11.5), (80, 43.8)]), Scale([(0, 54), (50, 27.8)]), .5)
    for line in ([(39.3, 9), (40.8, 9.2)], [(42.2, 9.1)] * 2, [(35.2, 24), (35.2, 25.8)], [(35.1, 32.5), (35.1, 33.6)], [(39.6, 2.9)] * 2, [(37.6, 13), (37.6, 15)], [(36.2, 28)] * 2, [(39.2, 26.3)] * 2, [(38.6, 23.8)] * 2):
        m.paint(line, 'l', False)
    for line in ([(35.9, -7), (36, -4.5)], [(38.2, 15.9), (37.5, 15.9)], [(39.6, 26), (40.2, 26.9), (40.8, 28.3), (41.3, 29.1), (42, 30)], [(38, 21), (38, 22.7)]):
        m.paint(line, WATER, False)
    for row in m.cells:
        # The map is round, but Spain and Babylonia aren't neighbors
        row[0] = row[1] = row[-1] = row[-2] = WATER

    def choose(lat, lon):
        if lon < 12 and lat < 37.3 and lat > 33.8: return 'gpph' if lon > -2 else 'pph'
        if lat < 33.8 and lon < 34: return 'pgp' if 20 < lon < 23.2 and lat > 31.8 else ('ddp' if lat > 32.4 else 'ddddd')
        if lon > 34 and lat < 37.5: return 'pgph' if lon < 37 else ('dddp' if lat < 35.5 else 'ppd')
        if lon > 26 and lat < 42.2: return 'phpg'
        if lon < 3.2 and lat < 43.3: return 'pphg' if lon > -7 else 'gfp'
        if lat < 38.6 and lon < 16: return 'gphg'
        if lat < 45.6 and lon < 19: return 'gghp' if lon < 14.5 else 'hfg'
        if lat < 43.8 and lon < 27: return 'hgpf'
        if lon > 27 and lat > 45: return 'pppg'
        if lat > 49.5: return 'ffgs' if lon < 18 else 'ffg'
        return 'ggfgp' if lon < 8 else 'gffp'

    m.climate(choose)
    for line, terrain, share in (
            ([(44, 7), (45.8, 7), (46.5, 9.5), (47, 13)], 'm', 1), ([(43, -1), (42.5, 2)], 'm', 1), ([(43, -6), (43, -3)], 'h', 1), ([(37.2, -3.5)] * 2, 'm', 1), ([(44.3, 9.5), (42.5, 13.3), (40, 16)], 'h', .8), ([(42.2, 13.7)] * 2, 'm', 1),
            ([(31.5, -7), (33, -4), (35, 2), (35.6, 7)], 'm', .8), ([(46, 14.5), (43.5, 18.5), (41, 20.7), (39, 21.6)], 'm', .8), ([(49, 20), (47.5, 25), (45.4, 25)], 'm', .9), ([(42.7, 24.5)] * 2, 'm', 1),
            ([(37, 31), (37.6, 35), (38.5, 39), (38.5, 42.5)], 'm', .8), ([(40.8, 36), (40.6, 41)], 'm', .8), ([(43.5, 41), (43, 43)], 'm', 1), ([(34.2, 36.2)] * 2, 'm', 1), ([(45, 3)] * 2, 'h', 1), ([(28.8, 33.8)] * 2, 'm', 1)):
        m.paint(line, terrain, True, share)
    for line in ([(27.9, 30.8), (30, 31.2), (31.2, 30.5)], [(30, 31.2), (31.3, 31.9)], [(48, 10), (48.3, 14.5), (47.8, 18.8), (45.3, 19.5), (44.6, 22), (43.8, 25.5), (45.2, 29)], [(45.2, 7.8), (45, 12)],
                 [(46.3, 6), (45.7, 4.8), (43.6, 4.6)], [(42.7, 12.3), (41.9, 12.5)], [(42.8, -3), (41.6, -1), (40.9, .6)], [(38, -4), (37, -6)], [(40, -4), (39.4, -8)], [(43.5, .7), (45, -.7)], [(46, 4), (47.6, 1.5), (47.3, -1.8)],
                 [(48, 4), (49, 2), (49.4, .4)], [(47.7, 8), (50, 7.7), (52, 5)], [(38.7, 39), (36, 38.4), (34.5, 41), (33.5, 43)], [(37.5, 41), (35, 43.3)], [(49, 26), (46.4, 30.3)], [(50.5, 30.6), (48, 35), (46.7, 32.6)], [(50, 15), (53, 12), (53.6, 10)]):
        m.paint(line, 'r')
    m.place({'Rome': (41.9, 12.5), 'Carthage': (36.8, 10.2), 'Capua': (41, 14.3), 'Tarentum': (40.6, 17), 'Ariminum': (44, 12.4), 'Pisae': (43.7, 10.6), 'Brundisium': (41.2, 15.8), 'Syracuse': (37.1, 15.2), 'Lilybaeum': (37.9, 12.6), 'Panormus': (38.1, 14.2),
                    'Caralis': (39.3, 9.1), 'Aleria': (42.2, 9.4), 'Hippo Regius': (36.8, 7.6), 'Leptis Magna': (32.6, 14.2), 'Thapsus': (35.4, 10.9), 'Cirta': (36.2, 5.6), 'Icosium': (36.6, 3), 'Tingis': (35.5, -5.6), 'Gades': (36.7, -6), 'Malaca': (36.9, -4), 'New Carthage': (37.8, -1.2), 'Ebusus': (39.6, 2.9),
                    'Pella': (40.7, 22.4), 'Athens': (38, 23.7), 'Corinth': (37.4, 22), 'Byzantium': (41.2, 28.7), 'Epidamnus': (41.3, 19.7), 'Ephesus': (38, 27.6), 'Knossos': (35.2, 25), 'Pergamon': (39.3, 27.5), 'Philippi': (41.2, 24.5),
                    'Alexandria': (31.1, 29.9), 'Memphis': (29.8, 31.1), 'Pelusium': (31, 32.6), 'Cyrene': (32.7, 21.8), 'Jerusalem': (31.8, 35.1), 'Tyre': (33.4, 35.4), 'Salamis': (35.1, 33.4), 'Ptolemais': (28.4, 30.8), 'Paraetonium': (31.2, 27),
                    'Antioch': (36.3, 36.3), 'Sardis': (38.6, 29.5), 'Tarsus': (37, 34.6), 'Dura Europos': (34.7, 40.8), 'Edessa': (37.1, 38.9), 'Palmyra': (34.4, 38.3), 'Ancyra': (39.9, 32.8), 'Nisibis': (37, 41.4),
                    'Lutetia': (48.8, 2.4), 'Lugdunum': (45.8, 4.9), 'Burdigala': (44.8, -.5), 'Massilia': (43.5, 5.5), 'Mediolanum': (45.5, 9.2), 'Tolosa': (43.5, 1.5), 'Gergovia': (46, 2.6), 'Cenabum': (47.7, 1), 'Bibracte': (47.2, 4.4), 'Vindobona': (48, 16)})
    return m


def border(m):
    """The map is round, but its two ends aren't neighbors"""
    for row in m.cells:
        row[0] = row[1] = row[-1] = row[-2] = WATER


def persia():
    m = Map('Persia', Scale([(0, 18), (80, 80)]), Scale([(0, 49), (50, 22)]), .5)
    for line in ([(35.2, 24), (35.2, 25.8)], [(35.1, 32.5), (35.1, 33.8)], [(36.2, 28)] * 2, [(39.2, 26.3)] * 2, [(38.6, 23.8)] * 2, [(45.3, 34), (46.3, 34)]):
        m.paint(line, 'l', False)
    for line in ([(39.6, 26), (40.2, 26.9), (40.8, 28.3), (41.3, 29.1), (42, 30)], [(38, 21), (38, 22.7)], [(27, 50.5), (26.3, 56), (24.5, 59)], [(22, 37), (27.5, 34.2)]):
        m.paint(line, WATER, False)
    border(m)

    def choose(lat, lon):
        if lon < 27 and lat > 35: return 'gphg' if lat < 43 else 'gpfg'
        if lat > 44 and lon < 48: return 'pppg'
        if lon < 34.5 and lat < 33: return 'ddddd'
        if lon < 44 and lat > 36.5: return 'phpg' if lat < 41.8 else 'gfhp'
        if lon < 37 and lat > 31: return 'pgph'
        if lon < 48 and lat > 31.5: return 'pgp' if lat > 34.5 else 'ddpp'
        if lon < 60 and lat < 31 and lon < 50: return 'ddddd'
        if lon > 74: return 'gppf' if lat < 34 else 'hmdp'
        if lon > 67 and lat < 34: return 'ppdg' if lon > 70 else 'dpdh'
        if lat > 41: return 'ddp' if lon > 50 else 'pdp'
        if lat > 36.5 and lon > 54: return 'dpdp'
        return 'dphd' if lat > 30 else 'dhdd'

    m.climate(choose)
    for line, terrain, share in (
            ([(43.5, 18.5), (41, 20.7), (39, 21.6)], 'm', .8), ([(42.7, 24.5)] * 2, 'm', 1), ([(37, 31), (37.6, 35), (38.5, 39), (38.5, 42.5)], 'm', .7), ([(43.5, 41), (42.5, 46)], 'm', 1), ([(37.5, 45), (34, 47.5), (30.5, 51.5)], 'm', .8),
            ([(36.5, 50), (36.3, 53.5)], 'm', 1), ([(34.8, 64), (35.5, 69), (36.5, 73), (35, 77)], 'm', .9), ([(39.5, 70), (41.5, 76)], 'm', .8), ([(32, 69.5), (28, 66.5)], 'h', .8), ([(34.2, 36.2)] * 2, 'm', 1), ([(28.8, 33.8)] * 2, 'm', 1)):
        m.paint(line, terrain, True, share)
    for line in ([(22.5, 31.8), (25.7, 32.6), (27.9, 30.8), (30, 31.2), (31.2, 30.5)], [(30, 31.2), (31.3, 31.9)], [(45.3, 19.5), (44.6, 22), (43.8, 25.5), (45.2, 29)], [(48.9, 34.5), (46.7, 32.6)], [(49, 39), (47.2, 39.4)],
                 [(39, 39), (36, 38.4), (34.5, 41), (32.5, 44.4), (30.5, 47.5)], [(38, 41), (35, 43.3), (33, 45), (31, 47.3)], [(34.5, 72.5), (32, 71), (29, 70), (25.5, 68.3), (24, 67.6)], [(32, 76), (30, 72), (29, 70.5)],
                 [(37, 69), (37.4, 65.5), (40, 62), (43.5, 59)], [(41, 71.5), (41, 68.5), (44.5, 65.5), (46, 61.5)], [(39.8, 33), (41.5, 35.8)], [(30, 78.2), (27, 79.5)]):
        m.paint(line, 'r')
    m.place({'Pella': (40.7, 22.4), 'Athens': (38, 23.7), 'Sparta': (37, 22.3), 'Larissa': (39.6, 22), 'Byzantium': (41.2, 28.4), 'Philippi': (41.2, 24.8), 'Epidamnus': (41.3, 19.7),
             'Sardis': (38.5, 28.5), 'Ephesus': (37.6, 27.4), 'Gordium': (39.7, 32), 'Tarsus': (37, 34.9), 'Tyre': (33.4, 35.4), 'Damascus': (33.8, 37), 'Trapezus': (41, 39.7), 'Arbela': (36.2, 44), 'Babylon': (32.5, 44.4), 'Susa': (32.2, 48.3),
             'Ecbatana': (34.8, 48.5), 'Persepolis': (29.9, 52.9), 'Rhagae': (35.6, 51.4), 'Hecatompylos': (36, 54.5), 'Artacoana': (34.3, 62.2), 'Bactra': (36.8, 66.9), 'Maracanda': (39.7, 67), 'Pura': (27.2, 60.7), 'Kapisa': (34.5, 69.2),
             'Memphis': (29.8, 31.1), 'Thebes': (25.7, 32.6), 'Sais': (31, 30.5), 'Pelusium': (31, 32.6), 'Siwa': (29.2, 25.5), 'Elephantine': (24, 33), 'Kamenka': (47.6, 34.4), 'Tanais': (47.3, 39.4), 'Neapolis': (45, 34.1), 'Tyras': (46.2, 30.3), 'Phanagoria': (45.3, 38),
             'Taxila': (33.7, 72.8), 'Sagala': (32.4, 74.6), 'Hastinapura': (29.2, 78), 'Multan': (30.2, 71.5), 'Pattala': (25.4, 68.3), 'Mathura': (27.5, 77.5)})
    return m


def steppe():
    m = Map('Steppe', Scale([(0, 7), (80, 147)]), Scale([(0, 63), (50, 8)]), .5)
    for line in ([(45, 9), (43, 12), (41, 15), (39, 16.5)], [(38, 22), (40, 22)], [(34, 131), (35, 135), (36.5, 139), (40, 140.5)], [(43, 142.5)] * 2, [(33, 131)] * 2, [(7.5, 80.7), (9, 80.7)], [(35.2, 33)] * 2, [(35.2, 25)] * 2, [(19, 109.8)] * 2, [(24, 121)] * 2):
        m.paint(line, 'l', False)
    for line in ([(40, 26), (40.8, 28.3), (42, 30)], [(12, 44), (12.5, 50)], [(27, 50.5), (26, 56), (24, 60)], [(27, 34.5), (20, 38.5), (14, 42.5), (12, 44)], [(33.8, 128.5), (35.5, 130)], [(57.8, 8), (57.8, 11), (55.5, 11.5)]):
        m.paint(line, WATER, False)
    border(m)

    def choose(lat, lon):
        if lat > 58: return 'ffft' if lon > 60 else 'fffg'
        if lon < 24 and lat > 44: return 'gggf'
        if lon < 24: return 'gph'
        if lon < 45 and lat > 50: return 'gffg'
        if lon < 60 and lat > 44: return 'pppg' if lat > 47 else 'ppd'
        if lat > 53: return 'fffp' if lon < 125 else 'ffft'
        if lon < 44 and lat > 36: return 'phpg'
        if lon < 36 and lat < 32: return 'ddddd'
        if lon < 48 and lat > 32: return 'pgp'
        if lon < 60 and lat < 31: return 'dddp'
        if 92 < lon and lat < 23: return 'jjg'
        if 68 < lon < 92 and lat < 30: return 'ggpp' if lon > 76 else 'pdp'
        if 70 < lon < 76 and lat < 34: return 'ppg'
        if 76 < lon < 100 and lat < 38: return 'hdhm'
        if lon < 68 and lat < 45: return 'dphd' if lat < 37 else 'dpdp'
        if lon > 127: return 'gfgh'
        if lat > 46: return 'pppg' if lon < 120 else 'gfpg'
        if lon < 84: return 'pdpp'
        if lat > 41 and lon < 118: return 'dpdp' if lat < 44 else 'ppd'
        if lon < 104 and lat > 36: return 'ddpd'
        return 'gggp' if lat < 35 else 'pgpg'

    m.climate(choose)
    for line, terrain, share in (
            ([(46, 7), (47, 13)], 'm', 1), ([(49, 20), (47.5, 25), (45.4, 25)], 'm', .8), ([(43.5, 41), (42, 47)], 'm', 1), ([(62, 59), (53, 58)], 'h', .8), ([(38, 31), (39, 42)], 'h', .7), ([(36.5, 45), (30, 52)], 'm', .8), ([(36.3, 53)] * 2, 'm', 1),
            ([(35, 68), (36, 74), (30, 81), (28, 88), (28, 96)], 'm', 1), ([(40, 70), (42, 78), (43.5, 86)], 'm', .8), ([(50, 87), (46.5, 94)], 'm', .8), ([(33, 85), (34, 95)], 'm', .6), ([(38, 99)] * 2, 'm', 1), ([(52, 98), (51, 104)], 'h', .7), ([(49, 108)] * 2, 'h', 1),
            ([(50, 120), (46, 120)], 'h', .8), ([(56, 120), (55, 132)], 'h', .7), ([(20, 74.5), (13, 76)], 'h', .8), ([(26, 100), (31, 102)], 'h', .8), ([(27, 117)] * 2, 'h', 1)):
        m.paint(line, terrain, True, share)
    for line in ([(48.5, 11), (47.5, 19), (45, 24), (45, 29)], [(57, 38), (56, 48), (50, 45.5), (46, 48)], [(53, 31), (47, 33)], [(52, 39), (47.5, 40)], [(38, 39), (34, 43), (30.5, 47.5)], [(29, 78), (25.5, 84), (23, 90)], [(33, 72), (25, 68)],
                 [(29, 103), (30, 112), (31.5, 121)], [(37, 103), (40, 109), (35, 111), (37.5, 119)], [(37, 69), (37.4, 65.5), (40, 62), (43.5, 59)], [(41, 71.5), (41, 68.5), (44.5, 65.5), (46, 61.5)], [(22.5, 31.8), (30, 31.2)], [(20, 101), (15, 105), (10, 106)],
                 [(48, 103), (50.5, 106)], [(48, 110), (51, 117), (48.5, 134), (53, 141)], [(51, 83), (60, 70)], [(47, 75), (44, 80)], [(23.5, 106), (23, 113)], [(53, 14), (50, 17)]):
        m.paint(line, 'r')
    m.place({'Karakorum': (47.2, 102.8), 'Avarga': (47.1, 109.2), 'Chinqai': (46.2, 96), 'Besh-Baliq': (44.2, 89), 'Almaliq': (44, 81.5), 'Kerulen': (48.3, 114.5),
             'Zhongdu': (39.9, 116.4), 'Kaifeng': (34.8, 114.3), 'Linan': (30.3, 120), 'Jingzhao': (34.3, 108.9), 'Chengdu': (30.7, 104), 'Guangzhou': (23.3, 113.3), 'Quanzhou': (25.2, 118), 'Ezhou': (30.5, 114.3), 'Liaoyang': (41.3, 123.2), 'Datong': (40.1, 112.5), 'Yidu': (36.7, 118.8),
             'Gurganj': (42.3, 59.5), 'Samarkand': (39.7, 67), 'Merv': (37.7, 62.2), 'Nishapur': (36.2, 58.5), 'Herat': (33.8, 62.2), 'Otrar': (43, 68.3), 'Isfahan': (32.7, 51.7), 'Ghazni': (33, 67.5), 'Tabriz': (38, 47.5),
             'Delhi': (28.6, 77.2), 'Lahore': (31.5, 74.3), 'Multan': (30, 71.3), 'Ajmer': (26.2, 74.6), 'Lakhnauti': (24.9, 88.1), 'Varanasi': (25.8, 82.8), 'Uch': (27, 70),
             'Vladimir': (56.1, 40.4), 'Novgorod': (58.5, 31.3), 'Kiev': (50.4, 30.5), 'Smolensk': (54.8, 32), 'Ryazan': (53.8, 40.5), 'Chernigov': (52, 33.5), 'Halych': (49.2, 25),
             'Nuremberg': (49.5, 11), 'Vienna': (48.2, 16.4), 'Prague': (50.6, 14.4), 'Magdeburg': (52.1, 11), 'Milan': (45.5, 9.5), 'Rome': (41.9, 12.5), 'Breslau': (51.5, 18)})
    return m


def atlantic():
    lon = Scale([(0, -122), (46, -34), (54, -12), (80, 23)])
    lat = Scale([(0, 63), (20, 34), (50, -42)])
    m = Map('Atlantic', lon, lat, .47)
    for line in ([(9.5, -83), (8.6, -80), (8, -77)], [(17, -95), (15, -91), (13, -86), (10, -84)], [(22.3, -83), (21.5, -79), (20.3, -75.5)], [(18.8, -72), (18.6, -69.5)], [(18.2, -66.5)] * 2, [(18.1, -77.3)] * 2, [(57.5, -4), (54, -2), (51.5, -1)],
                 [(53, -8)] * 2, [(56, 9.5), (54, 9.8)], [(45, 9), (43, 12), (41, 15), (39, 16.5)], [(37.5, 14)] * 2, [(40, 9)] * 2, [(28.3, -16)] * 2, [(38.7, -28)] * 2):
        m.paint(line, 'l', False)
    for line in ([(35.9, -13), (35.9, -4), (37.3, 2), (38.8, 6), (38, 10)], [(50, -5), (50.1, 0), (52.5, 3), (57.5, 4)], [(23.6, -83), (24, -79)], [(20, -74.2)] * 2, [(57.8, 8), (57.8, 11), (55.5, 12.7)], [(54, -5)] * 2):
        m.paint(line, WATER, False)
    border(m)

    def choose(lat, lon):
        if lon < -30:
            if lat > 57: return 'tttf'
            if lat > 48: return 'ffft' if lon > -95 else 'ffhp'
            if lat > 28:
                if lon > -95: return 'gggfgf' if lat < 45 else 'ffgg'
                if lon > -104: return 'pppg'
                return 'dhdp' if lat < 40 else 'hfpp'
            if lat > 14: return 'hdpg' if lon < -99 else 'gpgh' if lon < -92 else 'gjg'
            if lat > 7 and lon < -76: return 'jjg'
            if lat > 5: return 'pgpj'
            if lat > -12: return 'jjjjs' if lon < -48 else 'pgp'
            if lat > -25: return 'pppg' if lon > -62 else 'hdp'
            if lat > -38: return 'ggp'
            return 'php'
        if lat > 57: return 'ffh'
        if lat > 47: return 'gggf'
        if lat > 43.5: return 'ggpf'
        if lat > 36.5: return 'pphg' if lon < 4 else 'gph'
        if lat > 31: return 'pph' if lon < 11 else 'ddp'
        if lat > 16: return 'dddddd'
        if lat > 10: return 'ppd'
        if lat > 6: return 'ppg'
        if lat > -7: return 'jjjg'
        return 'pgp' if lat > -18 else 'dpd'

    m.climate(choose)
    for line, terrain, share in (
            ([(62, -120), (52, -118), (45, -113), (38, -107), (33, -106)], 'm', .9), ([(48, -121), (37, -118.5)], 'h', .8), ([(27, -104), (18, -101)], 'h', .8), ([(44, -73), (35, -83)], 'h', .8), ([(8, -74), (0, -77), (-12, -74), (-20, -67), (-35, -70)], 'm', .7),
            ([(-20, -44)] * 2, 'h', 1), ([(62, 9)] * 2, 'm', 1), ([(46, 7), (47, 13)], 'm', 1), ([(43, 0)] * 2, 'm', 1), ([(32, -6), (35, 4)], 'h', 1), ([(45, 3)] * 2, 'h', 1)):
        m.paint(line, terrain, True, share)
    for line in ([(47, -94), (38, -90.5), (30, -90)], [(47, -110), (43, -98), (38.7, -91)], [(39, -80), (37, -89)], [(-4, -73), (-3, -60), (-1, -50)], [(8, -66), (8.5, -62)], [(-18, -53), (-27, -58), (-34, -59)], [(44, -78), (47, -71)], [(36, -106), (31, -106), (26, -98)],
                 [(11, -5), (16, -3), (12, 4), (5, 6)], [(48.5, 11), (47.5, 19)], [(51, 7), (52, 5)], [(48, 4), (49, 1)], [(46, 4), (47.3, -1)], [(45.7, 4.8), (43.8, 4.6)], [(41.6, -1), (40.9, .6)], [(39.8, -4), (39, -8)], [(1, 19), (-6, 13)]):
        m.paint(line, 'r')
    m.place({'Toledo': (39.9, -4), 'Seville': (37.4, -6), 'Barcelona': (41.4, 1.6), 'Burgos': (42.6, -3.5), 'Valencia': (39.2, -.5), 'Santo Domingo': (18.6, -70), 'Lisbon': (38.9, -8.7), 'Porto': (41.5, -8.3), 'Ceuta': (34.9, -5.3), 'Elmina': (6, -1.3),
             'London': (51.5, -.5), 'York': (54, -1.5), 'Bristol': (51.5, -3.5), 'Dublin': (53.3, -7), 'Paris': (48.8, 2.4), 'Lyon': (45.8, 4.9), 'Bordeaux': (44.8, .3), 'Brest': (48.2, -3), 'Marseille': (43.8, 5.6), 'Reims': (49.8, 5),
             'Tenochtitlan': (19.4, -99.1), 'Huaxyacac': (17, -96.7), 'Tochpan': (21.5, -98), 'Xoconochco': (15, -92.5), 'Zacatula': (18.5, -102.5), 'Chichen Itza': (20.7, -88.6),
             'Cusco': (-13.5, -72), 'Quito': (-.2, -78.5), 'Chan Chan': (-8.1, -78.5), 'Pachacamac': (-12.2, -76.5), 'Tumebamba': (-4, -79), 'Chucuito': (-16.5, -69.9), 'Samaipata': (-18.2, -63.8), 'Copiapo': (-27.4, -70)})
    return m


def islands():
    m = Map.__new__(Map)
    m.name, m.places, m.more = 'Islands', {}, {}
    rng = random.Random(1991)

    def field(size, cells=40):
        grid = [[rng.random() for _ in range(60)] for _ in range(60)]
        def value(x, y):
            x, y = x / size, y / size
            ix, iy = int(x), int(y)
            fx, fy = x - ix, y - iy
            fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
            return (grid[iy][ix] * (1 - fx) + grid[iy][ix + 1] * fx) * (1 - fy) + (grid[iy + 1][ix] * (1 - fx) + grid[iy + 1][ix + 1] * fx) * fy
        return value

    coast, height, wet, fine = field(6), field(4.5), field(5), field(2)
    tile = [[WATER] * 40 for _ in range(H)]
    for y in range(3, H - 3):
        for x in range(3, 37):
            distance = math.hypot((x - 19.5) / 15.5, (y - 24.5) / 18)
            if distance + (coast(x, y) - .5) * .75 + (fine(x, y) - .5) * .22 < .84:
                h, w = height(x, y) * .7 + fine(x, y) * .3, wet(x, y) * .75 + fine(y, x) * .25
                tile[y][x] = 'm' if h > .82 else 'h' if h > .68 else 'f' if w > .66 else 'g' if w > .4 else 'p' if w > .24 else 'd'
    # A river from the hills to each side
    for start, step in (((19, 24), (1, 0)), ((18, 26), (0, 1)), ((17, 22), (-1, 0))):
        x, y = start
        while 0 < y < H - 1 and 0 < x < 39 and tile[y][x] != WATER:
            tile[y][x] = 'r'
            if fine(x * 3 % 50, y * 3 % 50) > .55:
                x, y = (x, y + 1) if step[0] else (x + 1, y)
                if tile[y][x] == WATER: break
                tile[y][x] = 'r'
            x, y = x + step[0], y + step[1]
    # The pattern of the special resources and huts is the same again after 36 cells to the right and 4 down
    m.cells = [[WATER] * W for _ in range(H)]
    for y in range(H):
        for x in range(40):
            if tile[y][x] != WATER:
                m.cells[y - 2][x] = m.cells[y + 2][x + 36] = tile[y][x]
    for y in (0, H - 1):
        m.cells[y] = ['a'] * W
    for i, name in enumerate(('West', 'East')):
        x, y = min(((x, y) for y in range(H) for x in range(3, 37) if tile[y][x] == 'r'), key=lambda c: abs(c[0] - 21) + abs(c[1] - 25))
        m.places[name] = (x + 36 * i, y - 2 + 4 * i)
    return m


def earth():
    """The large world of Civilization Expanded, where the poles are open. So the opposite side has to be half of the map away"""
    m = draw_world('Earth', Scale([(0, -169), (160, 191)]), Scale([(0, 90), (4, 82), (92, -60), (100, -90)]))
    for y in range(H):
        for x in range(W):
            if m.lat.degree(y + .5) < -60 and m.cells[y][x] != WATER or y >= H - 2:
                m.cells[y][x] = 'a' if m.noise[y][x] < .9 else 't'
            elif y < 3 or y == 3 and m.noise[y][x // 3] < .5:
                m.cells[y][x] = 'a' if m.noise[y][x] < .8 else 't'
    m.place(NATIONS)
    return m


maps = [dawn_and_war(), mediterranean(), islands(), persia(), steppe(), atlantic()]
text = '''namespace OpenCiv1.Scenarios
{
	/// <summary>
	/// Made by ios/Scenarios/make-maps.py from the coastlines of Natural Earth (public domain), don't change it here.
	/// The letters are desert, plains, grassland, forest, hills, mountains, tundra, arctic, swamp, jungle, water (.) and river
	/// </summary>
	public static class ScenarioMaps
	{
		public const string Letters = "%s";
''' % LETTERS
for m in maps:
    text += f'\n\t\tpublic const string {m.name} = @"\n' + '\n'.join(''.join(row) for row in m.cells) + '";\n'
    for group, places in {'': m.places, **m.more}.items():
        text += f'\n\t\tpublic static readonly Dictionary<string, (int X, int Y)> {m.name}Places{group} = new()\n\t\t{{\n'
        text += ''.join(f'\t\t\t["{name}"] = ({x}, {y}),\n' for name, (x, y) in places.items()) + '\t\t};\n'
text += '\t}\n}\n'
target = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src', 'Game', 'Scenarios', 'ScenarioMaps.cs')
open(target, 'w').write(text)

W, H = 160, 100
large = earth()
maps.append(large)
open(os.path.join(os.path.dirname(target), '..', 'Expanded', 'EarthMap.cs'), 'w').write('''#if EXPANDED
namespace OpenCiv1.Expanded
{
	/// <summary>
	/// The Earth for large worlds. Made by ios/Scenarios/make-maps.py from the coastlines of Natural Earth (public domain), don't change it here.
	/// The letters are the same as in ScenarioMaps
	/// </summary>
	public static class EarthMap
	{
		/// <summary>Where the civilizations start, by their nationality</summary>
		public static readonly Dictionary<string, (int X, int Y)> Places = new()
		{
''' + ''.join(f'\t\t\t["{name}"] = ({x}, {y}),\n' for name, (x, y) in large.places.items()) + '\t\t};\n\n\t\tpublic const string Map = @"\n' + '\n'.join(''.join(row) for row in large.cells) + '";\n\t}\n}\n#endif\n')

if len(sys.argv) > 2:
    for m in maps:
        size, W, H = 12, len(m.cells[0]), len(m.cells)
        dots = {p: n for places in (m.places, *m.more.values()) for n, p in places.items()}
        rows = b''
        for y in range(H * size):
            row = bytearray(b'\0')
            for x in range(W * size):
                cell = (x // size, y // size)
                dot = cell in dots and 3 <= x % size < 9 and 3 <= y % size < 9
                row += bytes((220, 30, 30) if dot else COLORS[m.cells[cell[1]][cell[0]]])
            rows += bytes(row)
        chunk = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
        open(os.path.join(sys.argv[2], m.name + '.png'), 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', W * size, H * size, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(rows)) + chunk(b'IEND', b''))

"""The units of Civilization Expanded: large pictures for the encyclopedia, drawn from simple shapes."""
import math, random
from raster import *

W, H = 158, 61
SKIN, SKIN2 = 'e2b088', 'b57a50'

def sky(seed, ground=None):
    c = Canvas(W, H)
    r = random.Random(seed)
    g = grad(0, 2, 'b4d6e6', 0, 58, 'e2eef2')
    # The torn edge of a watercolour
    top, bottom = [], []
    for k in range(0, 27):
        x = 4 + k * 5.8
        e = 5 if k in (0, 26) else 0
        top.append((x, 2 + r.random() * 4 + e)); bottom.append((x, 59 - r.random() * 4 - e))
    c.poly(top + bottom[::-1], g)
    for _ in range(10):
        x, y = 15 + r.random() * 125, 6 + r.random() * 25
        c.ell(x, y, 8 + r.random() * 12, 1 + r.random() * 1.6, mix('cfe5ee', 'e8f3f6', r.random()))
    if ground == 'sea':
        c.poly([(3, 47), (155, 46), (152, 57), (100, 59), (40, 58), (6, 56)], grad(0, 46, '4f8fae', 0, 59, 'a8cfde'))
        for _ in range(30):
            x, y = 8 + r.random() * 138, 48 + r.random() * 9
            c.line(x, y, x + 5 + r.random() * 7, y, .8, mix('d6ecf3', '6ea6c0', r.random()))
    elif ground:
        c.poly([(5, 54), (40, 52), (90, 53), (150, 52), (154, 56), (110, 59), (50, 58), (10, 58)], grad(0, 52, ground, 0, 59, mix(ground, 'ffffff', .35)))
    return c

def limb(c, x0, y0, x1, y1, w, col):
    c.line(x0, y0, x1, y1, w, col); c.ell(x1, y1, w / 2, w / 2, col); c.ell(x0, y0, w / 2, w / 2, col)

def man(c, x, base, coat, legs, hat='none', hatcol='333333', skin=SKIN, arms='down', belt=None, stride=0, s=1.0, boots='2a2420', pack=None):
    """Somebody who stands on the line at base. Arms: down, gun, bow, point, pike, none"""
    X = lambda v: x + v * s
    Y = lambda v: base - v * s
    dark, light = mix(coat, '000000', .35), mix(coat, 'ffffff', .22)
    ld = mix(legs, '000000', .35)
    if pack:
        c.poly([(X(-7), Y(36)), (X(-3), Y(37)), (X(-3), Y(24)), (X(-7), Y(25))], pack)
    limb(c, X(-2), Y(21), X(-3 - stride), Y(3), 4 * s, ld); limb(c, X(2), Y(21), X(3 + stride), Y(3), 4 * s, legs)
    c.poly([(X(-5 - stride), Y(4)), (X(-1 - stride), Y(4)), (X(-stride), Y(0)), (X(-5 - stride), Y(0))], boots)
    c.poly([(X(1 + stride), Y(4)), (X(5 + stride), Y(4)), (X(7 + stride), Y(0)), (X(1 + stride), Y(0))], boots)
    if arms in ('gun', 'bow', 'pike'):
        limb(c, X(-4), Y(35), X(2), Y(28), 3.4 * s, dark)
    c.poly([(X(-5.5), Y(37)), (X(5.5), Y(37)), (X(5), Y(20)), (X(-5), Y(20))], grad(X(-6), 0, dark, X(5), 0, light))
    if belt:
        c.rect(X(-5), Y(24), 10 * s, 2 * s, belt); c.line(X(-5), Y(36), X(5), Y(24), 1.6 * s, belt)
    if arms == 'down':
        limb(c, X(-6), Y(35), X(-7), Y(23), 3.4 * s, dark); limb(c, X(6), Y(35), X(7), Y(23), 3.4 * s, light)
        c.ell(X(-7), Y(21.5), 1.8 * s, 1.8 * s, skin); c.ell(X(7), Y(21.5), 1.8 * s, 1.8 * s, skin)
    elif arms == 'point':
        limb(c, X(-6), Y(35), X(-7), Y(23), 3.4 * s, dark); limb(c, X(5), Y(35), X(15), Y(38), 3.4 * s, light); c.ell(X(17), Y(38.5), 1.9 * s, 1.5 * s, skin)
    elif arms == 'gun':
        limb(c, X(5), Y(35), X(8), Y(28), 3.4 * s, light)
    c.rect(X(-1.7), Y(39), 3.4 * s, 3 * s, mix(skin, SKIN2, .6))
    c.ell(X(.3), Y(42.5), 3.6 * s, 4.4 * s, grad(X(-3), 0, mix(skin, SKIN2, .7), X(3), 0, skin))
    c.ell(X(2), Y(43), .6 * s, .6 * s, '30221a')
    h = hexa(hatcol); hl = mix(h, 'ffffff', .3)
    if hat == 'helmet':
        c.poly([(X(-4.6), Y(43)), (X(-4), Y(47)), (X(0), Y(49)), (X(4), Y(47)), (X(4.8), Y(43.6))], grad(X(-4), 0, h, X(4), 0, hl))
    elif hat == 'cap':
        c.poly([(X(-4), Y(44)), (X(-4), Y(47)), (X(2), Y(48)), (X(4.4), Y(46)), (X(7), Y(44.6))], h)
    elif hat == 'beret':
        c.ell(X(-1), Y(46.4), 5 * s, 2 * s, h)
    elif hat == 'fedora':
        c.poly([(X(-3.6), Y(45)), (X(-3), Y(50)), (X(3), Y(50)), (X(3.6), Y(45))], h); c.ell(X(0), Y(45.4), 6.8 * s, 1.5 * s, mix(h, '000000', .2))
    elif hat == 'broad':
        c.ell(X(0), Y(46), 7 * s, 1.6 * s, h); c.poly([(X(-3.4), Y(46)), (X(-2.4), Y(50)), (X(2.4), Y(50)), (X(3.4), Y(46))], hl)
    elif hat == 'kettle':
        c.ell(X(0), Y(45), 6.4 * s, 1.5 * s, h); c.ell(X(0), Y(46), 4 * s, 3.2 * s, grad(X(-4), 0, h, X(4), 0, hl))
    elif hat == 'hair':
        c.poly([(X(-4), Y(41)), (X(-4), Y(47)), (X(1), Y(48)), (X(4), Y(45.4)), (X(-2), Y(44.6))], h)
    elif hat == 'hood':
        c.poly([(X(-5), Y(37)), (X(-4.6), Y(46)), (X(0), Y(49)), (X(3.6), Y(47)), (X(1), Y(45)), (X(0), Y(38))], h)
    return c

def rifle(c, x, y, a=0, n=26, col='3a2a1c'):
    dx, dy = math.cos(a), math.sin(a)
    c.line(x, y, x + dx * n * .45, y + dy * n * .45, 2.4, col); c.line(x + dx * n * .3, y + dy * n * .3, x + dx * n, y + dy * n, 1.2, '303236')

def pine(c, x, base, h, snow=False):
    for k in range(4):
        w = h * (.12 + k * .07); y = base - h + k * h * .22
        c.poly([(x, y), (x + w, y + h * .3), (x - w, y + h * .3)], grad(x - w, 0, '1c4a2c', x + w, 0, '4c8650'))
        if snow:
            c.poly([(x, y), (x + w * .5, y + h * .13), (x, y + h * .1), (x - w * .5, y + h * .14)], 'f4f8fa')
    c.rect(x - 1, base - h * .06, 2, h * .06, '4a3020')

def tree(c, x, base, h, seed=1):
    r = random.Random(seed)
    c.poly([(x - 1.6, base), (x - 1, base - h * .5), (x + 1, base - h * .5), (x + 1.8, base)], '5a3e26')
    for _ in range(16):
        c.ball(x + (r.random() - .5) * h * .6, base - h * (.45 + r.random() * .45), h * .13, '6fa35a', '24512e')

def horse(c, x, base, col, s=1.0):
    d, l = mix(col, '000000', .4), mix(col, 'ffffff', .18)
    X = lambda v: x + v * s
    Y = lambda v: base - v * s
    for pts in ([(-10, 18), (-15, 11), (-21, 7)], [(9, 17), (17, 13), (16, 5)]):
        c.path([(X(a), Y(b)) for a, b in pts], 2.8 * s, d)
    c.path([(X(-15), Y(24)), (X(-21), Y(23)), (X(-25), Y(14))], 2.6 * s, '2c2018')
    c.poly([(X(-15), Y(25)), (X(-6), Y(26)), (X(6), Y(25)), (X(12), Y(27)), (X(13), Y(18)), (X(7), Y(13)), (X(-6), Y(14)), (X(-14), Y(15))], grad(0, Y(27), l, 0, Y(13), d))
    c.poly([(X(8), Y(26)), (X(16), Y(37)), (X(20), Y(37)), (X(20), Y(31)), (X(13), Y(18))], grad(0, Y(37), l, 0, Y(18), col))
    c.poly([(X(16), Y(38)), (X(18), Y(40)), (X(20), Y(37)), (X(28), Y(31)), (X(27), Y(28)), (X(20), Y(30))], col)
    c.path([(X(7), Y(26)), (X(11), Y(33)), (X(17), Y(39))], 2.2 * s, '2c2018')
    c.ell(X(20.5), Y(35), .7 * s, .7 * s, '000000')
    for pts in ([(-11, 17), (-7, 9), (-13, 3)], [(8, 16), (14, 9), (22, 10)]):
        c.path([(X(a), Y(b)) for a, b in pts], 3 * s, col)
    c.path([(X(26), Y(30)), (X(14), Y(28)), (X(2), Y(28))], .7 * s, '1c1410')

def archers():
    c = sky(1, '8fa56a')
    for k, x in enumerate((48, 76, 104)):
        man(c, x, 57, ('6b7a3a', '8a4a2c', '4c6a4a')[k], '7a6a52', 'hood', ('55622e', '6e3a22', '3a5438')[k], arms='bow', belt='3a281a', stride=2)
        limb(c, x + 5, 22, x + 13, 21, 3.2, ('7f8f48', 'a45c38', '5c7c58')[k]); c.ell(x + 15, 21, 1.7, 1.7, SKIN)
        c.arc(x + 8, 21, 8, 17, -80, 80, 1.6, '5a3818')
        c.path([(x + 9.4, 4.4), (x - 1, 21), (x + 9.4, 37.6)], .6, 'f4f0e0')
        c.line(x - 1, 21, x + 22, 21, 1, 'c8a868'); c.poly([(x + 22, 19.4), (x + 26, 21), (x + 22, 22.6)], '6a7076')
        c.poly([(x - 8, 14), (x - 4, 13), (x - 3, 27), (x - 7, 28)], '6a4424')
        for q in range(3): c.line(x - 7 + q * 1.4, 14, x - 8.6 + q * 1.4, 9, .9, 'f0ead8')
    return c

def pikemen():
    c = sky(2, '9a9466')
    for k in range(7):
        c.line(26 + k * 15, 54, 58 + k * 15, 5, 1.3, '7a5a34'); c.poly([(56.6 + k * 15, 8), (61 + k * 15, 1), (59.6 + k * 15, 9)], 'b8c0c6')
    for k, x in enumerate((38, 62, 86, 110)):
        man(c, x, 58, 'a33a2a' if k % 2 else 'c9a23a', 'c9a23a' if k % 2 else 'a33a2a', 'kettle', '7f888e', arms='pike', stride=2)
        c.poly([(x - 5.4, 21), (x + 5.4, 21), (x + 4.4, 34), (x - 4.4, 34)], grad(x - 5, 0, '6a7278', x + 5, 0, 'd2d9dd'))
        limb(c, x + 5, 24, x + 9, 30, 3.2, 'c9a23a' if k % 2 else 'a33a2a'); c.ell(x + 9.6, 31, 1.8, 1.8, SKIN)
    return c

def explorer():
    c = sky(3, 'a7a06a')
    c.poly([(8, 53), (30, 30), (44, 40), (62, 22), (84, 44), (100, 36), (126, 53)], grad(0, 22, '93aeb8', 0, 53, 'c2d2cc'))
    c.poly([(62, 22), (69, 29), (63, 28), (57, 31), (54, 29)], 'f4f8f8')
    c.poly([(70, 60), (74, 54), (92, 52), (150, 50), (154, 58)], '8a8a58')
    man(c, 88, 55, 'b08c54', '5c4c38', 'broad', '6a4a2c', arms='point', belt='4a301c', stride=3, pack='7a4a2a')
    c.line(80, 32, 74, 56, 1.4, '6a4626')
    # The map in the other hand
    c.poly([(100, 34), (118, 31), (121, 43), (103, 46)], 'f2e4b8'); c.path([(103, 37), (108, 40), (112, 35), (118, 39)], .9, '9a4a2a'); c.path([(105, 43), (111, 42), (118, 41)], .7, '4a7a9a')
    limb(c, 94, 22, 101, 36, 3.2, 'c49e64'); c.ell(102, 37, 1.8, 1.8, SKIN)
    tree(c, 134, 54, 26, 4)
    return c

def dragoons():
    c = sky(4, '9aa06a')
    for x, col, s in ((52, '5a3a22', .92), (102, '8a5430', 1.0)):
        horse(c, x, 57, col, s)
        y = 57 - 26 * s
        limb(c, x + 1, y + 1, x + 5, y + 13, 4, 'e8e4d6'); c.poly([(x + 3, y + 10), (x + 7.5, y + 10), (x + 10, y + 17), (x + 3, y + 17)], '1e1a18')
        c.poly([(x - 5, y - 16), (x + 4, y - 16), (x + 4, y + 2), (x - 5, y + 2)], grad(x - 5, 0, '1c3a6a', x + 5, 0, '4a74b0')); c.line(x - 4, y - 15, x + 4, y, 1.6, 'f0ead8')
        c.ell(x, y - 20, 3.4, 4, SKIN)
        c.poly([(x - 5, y - 20), (x - 4, y - 25), (x + 1, y - 27), (x + 5, y - 22)], grad(x - 4, 0, '9a7a28', x + 4, 0, 'f0d070')); c.path([(x - 1, y - 27), (x - 6, y - 25), (x - 8, y - 16)], 2.4, '7a1c1c')
        limb(c, x + 3, y - 13, x + 11, y - 12, 3.2, '4a74b0'); c.ell(x + 12, y - 12, 1.7, 1.7, SKIN); rifle(c, x + 6, y - 11, -.12, 27)
        c.line(x - 5, y + 2, x - 12, y + 14, 1.2, 'c0c6ca')
    return c

def engineers():
    c = sky(5, 'a89a72')
    # A bulldozer with two men
    c.poly([(60, 34), (96, 34), (100, 46), (56, 46)], grad(0, 34, 'f0c23a', 0, 46, 'b8861a')); c.poly([(66, 18), (86, 18), (88, 34), (64, 34)], grad(64, 0, 'c8941e', 88, 0, 'f4cc4c'))
    c.poly([(68, 20), (84, 20), (85.6, 31), (66.6, 31)], '7aa6b8'); c.line(76, 20, 76, 31, 1, 'b8861a'); c.rect(64, 15.4, 26, 3, 'b07c14'); c.rect(92, 20, 3, 14, '3a3a3a')
    c.poly([(54, 45), (100, 45), (106, 50), (100, 56), (54, 56), (48, 50)], '2e2e2c')
    for k in range(6): c.ball(56 + k * 9, 50.6, 4, 'b0a48c', '5a5040')
    c.line(98, 47, 116, 50, 3.4, 'a07818'); c.poly([(114, 34), (119, 36), (120, 48), (124, 57), (116, 57)], grad(114, 0, '6a6e70', 122, 0, 'd0d4d6'))
    c.poly([(118, 57), (122, 49), (132, 48), (142, 53), (148, 58)], '7a5c3a'); c.speckle(122, 50, 22, 7, ['5e4428', '977550'], 24, 2, .9)
    man(c, 34, 58, 'd8742a', '3c5472', 'helmet', 'f0c830', arms='point', belt='f4ead0'); c.poly([(48, 14), (59, 11), (61, 20), (50, 23)], 'f2f4f4'); c.path([(50, 20), (54, 14), (59, 17)], .8, '3a6a9a')
    return c

def hull(c, pts, light, dark):
    ys = [p[1] for p in pts]; c.poly(pts, grad(0, min(ys), light, 0, max(ys), dark))

def destroyer():
    c = sky(6, 'sea')
    hull(c, [(14, 38), (30, 40), (120, 40), (148, 34), (141, 50), (24, 51)], 'aab4ba', '565f66')
    c.poly([(24, 51), (141, 50), (139, 52), (26, 53)], '7a2c24')
    c.poly([(56, 40), (58, 31), (92, 31), (98, 40)], grad(0, 31, 'c2cacf', 0, 40, '848e95')); c.poly([(68, 31), (70, 22), (86, 22), (90, 31)], grad(68, 0, '8c969d', 90, 0, 'd0d7db'))
    for k in range(5): c.rect(72 + k * 3.2, 25, 2, 2, '26343c')
    c.poly([(48, 40), (47, 29), (55, 28), (56, 40)], grad(47, 0, '6a747b', 56, 0, 'b2bbc1')); c.rect(46.4, 27, 9, 2.6, '30363a')
    c.line(79, 22, 79, 5, 1.2, '4a5359'); c.line(73, 11, 85, 11, 1, '4a5359'); c.line(75, 15, 83, 15, .8, '4a5359'); c.poly([(79, 6), (89, 8), (79, 10)], 'b83a30')
    for x in (108, 34):
        d = 1 if x > 60 else -1
        c.poly([(x - 6, 40), (x - 5, 34), (x + 4, 34), (x + 6, 40)], grad(x - 6, 0, '7c868d', x + 6, 0, 'c6ced2')); c.line(x + 4 * d, 36, x + 18 * d, 31, 1.6, '555e65')
    for k in range(9): c.ell(30 + k * 12, 45, .8, .8, '38424a')
    c.poly([(148, 34), (156, 52), (141, 52)], 'e8f4f8'); c.path([(20, 52), (60, 53.4), (110, 52.8), (150, 53)], 1.2, 'eef8fa')
    return c

def alpine():
    c = sky(7)
    c.poly([(8, 57), (34, 18), (50, 34), (74, 6), (104, 40), (122, 24), (150, 57)], grad(0, 6, '9db4c4', 0, 57, 'dfe9ee'))
    c.poly([(74, 6), (86, 20), (80, 20), (75, 27), (69, 19), (62, 21)], 'ffffff'); c.poly([(34, 18), (42, 26), (35, 27), (28, 29)], 'ffffff'); c.poly([(74, 6), (104, 40), (92, 40), (80, 24)], '7f99ab')
    c.poly([(4, 50), (60, 47), (154, 55), (150, 59), (10, 59)], 'f6fafc')
    for x, h in ((22, 26), (134, 30), (146, 22)): pine(c, x, 57, h, True)
    for x in (62, 98):
        c.line(x - 14, 56.5, x + 16, 58, 1.8, '8a3a24'); c.line(x + 16, 58, x + 19, 56, 1.4, '8a3a24')
        man(c, x, 56.5, 'eef2f2', 'd8e0e2', 'helmet', 'f6f8f8', arms='gun', belt='8a8e84', stride=3, pack='6a7058'); rifle(c, x - 1, 28, -.35)
    return c

def spy():
    c = sky(8)
    c.poly([(12, 56), (12, 14), (52, 10), (52, 56)], grad(12, 0, '6c5a50', 52, 0, '8e7a6c'))
    for y in range(12, 56, 5):
        c.line(12, y + 3, 52, y, .6, '5a4a40')
    c.rect(24, 24, 13, 17, '2a2420'); c.rect(25.6, 25.6, 9.8, 14, 'f4d878'); c.line(30.5, 25, 30.5, 40, 1, '2a2420'); c.poly([(28, 40), (28.4, 33), (30, 30), (32.6, 33), (33, 40)], '3a3028')
    # The lamp and its light
    c.poly([(116, 14), (92, 57), (146, 57)], grad(0, 14, 'f8efb8', 0, 57, 'd8e6e6')); c.rect(115, 14, 2, 43, '30363a'); c.poly([(111, 8), (121, 8), (119, 15), (113, 15)], 'fdf6c8'); c.poly([(110, 8), (116, 4), (122, 8)], '30363a')
    c.poly([(74, 57), (92, 57), (86, 59), (70, 59)], '8a9aa0')
    coat = 'a08a62'
    man(c, 82, 57, coat, '3a3632', 'fedora', '5a4a36', arms='none')
    c.poly([(75, 21), (89, 21), (93, 46), (71, 46)], grad(72, 0, '6e5c3e', 92, 0, 'c6ae80')); c.line(82, 22, 82.6, 46, .8, '5a4a30'); c.rect(73, 33, 18, 2.2, '4e3e28')
    c.poly([(76, 21), (82, 27), (88, 21), (87, 15.6), (77, 15.6)], mix(coat, '000000', .3)); c.rect(80, 13.4, 7, 1.8, '18181a')
    limb(c, 75, 24, 72, 38, 4, '7a6644'); limb(c, 89, 24, 92, 36, 4, 'c6ae80'); c.rect(87, 38, 14, 10, '4a2c1a'); c.rect(92, 36, 4, 2.4, '2e1a10'); c.ell(93, 37.4, 1.9, 1.9, SKIN)
    return c

def marines():
    c = sky(9, 'sea')
    hull(c, [(98, 22), (150, 26), (146, 50), (104, 52)], '98a48e', '56604e'); c.poly([(98, 22), (104, 52), (84, 57), (78, 53), (92, 48)], grad(78, 0, '3e463a', 100, 0, '7a8672'))
    for k in range(5): c.line(104 + k * 9, 24 + k, 107 + k * 8, 51, .8, '4a5444')
    c.poly([(4, 52), (50, 49), (92, 54), (60, 59), (10, 58)], 'e0cf9e'); c.path([(50, 49.6), (74, 52), (94, 55)], 1.6, 'ffffff')
    for x, b in ((82, 57), (60, 57.4), (36, 58)):
        man(c, x, b, '66744a', '58643e', 'helmet', '4a5634', arms='gun', belt='b0a878', stride=4, pack='4e5838'); rifle(c, x - 3, b - 29, -.2 if x != 60 else -.55)
    return c

def partisans():
    c = sky(10, '7c8a56')
    for x, h, s in ((16, 44, 1), (34, 36, 2), (124, 40, 3), (144, 46, 5)): tree(c, x, 56, h, s)
    man(c, 62, 57, '6a5238', '4a4a44', 'beret', '2a2a30', arms='gun', belt='2e2218', stride=3); rifle(c, 58, 28, -.3)
    man(c, 88, 58, '8a8a7c', '5a4632', 'cap', '4a3a2a', arms='gun', stride=2); rifle(c, 85, 30, .12); c.path([(83, 23), (93, 37)], 1.6, 'b08a3a')
    man(c, 112, 57, '7a2e28', '3e4654', 'hair', '3a2418', arms='point', stride=2)
    for x in (52, 74, 98, 130): c.poly([(x - 9, 59), (x - 6, 52), (x - 2, 55), (x, 49), (x + 3, 54), (x + 7, 51), (x + 9, 59)], '4e6e3a')
    return c

def wheel(c, x, y, r):
    c.ell(x, y, r, r, '2c2a28'); c.ell(x, y, r * .78, r * .78, '8a7a5c')
    for k in range(6):
        a = k * math.pi / 6; c.line(x - r * .8 * math.cos(a), y - r * .8 * math.sin(a), x + r * .8 * math.cos(a), y + r * .8 * math.sin(a), 1.3, '4c4232')
    c.ball(x, y, r * .24, 'c0b090', '5a4e3a')

def fieldgun():
    c = sky(11, 'a79c6e')
    c.poly([(26, 55), (62, 38), (66, 42), (32, 58)], '5a6440')
    c.poly([(60, 34), (134, 14), (136, 18.6), (64, 42)], grad(0, 14, 'a2ac82', 0, 42, '4e583a')); c.poly([(133, 12.4), (140, 11), (142, 17), (135, 19.4)], '5a6440')
    c.poly([(56, 32), (74, 27), (76, 35), (58, 41)], '707c54'); c.poly([(80, 16), (88, 14), (91, 47), (82, 49)], grad(80, 0, '59633f', 91, 0, '9aa578')); c.line(74, 41, 96, 34, 2.4, '4a5238')
    wheel(c, 78, 45, 12.6)
    man(c, 40, 57, '6e6a4a', '6e6a4a', 'helmet', '5a5a3e', arms='point', belt='3a2e1e', s=.92)
    for k in range(5): c.rect(108 + k * 6, 48, 4, 9, grad(108 + k * 6, 0, '8a6a22', 112 + k * 6, 0, 'f0d27a')); c.poly([(108 + k * 6, 48), (110 + k * 6, 42), (112 + k * 6, 48)], '7a8288')
    return c

def paratroopers():
    c = sky(12)
    c.poly([(108, 9), (150, 6), (154, 9), (150, 13), (110, 14), (102, 12)], grad(0, 6, 'b0b8a4', 0, 14, '6a745e')); c.poly([(124, 11), (138, 10), (130, 20), (124, 20)], '7a846c'); c.poly([(146, 8), (153, 1), (155, 2), (152, 9)], '7a846c'); c.ell(120, 11, 1, 1, '26343c')
    for x, y, s in ((36, 4, 1.0), (74, 10, .86), (112, 24, .62), (138, 27, .42)):
        X = lambda v: x + v * s
        Y = lambda v: y + v * s
        for k in range(6):
            a0, a1 = -20 + k * 40 / 6, -20 + (k + 1) * 40 / 6
            z = lambda a: Y(15 - 13 * math.cos(a / 20 * math.pi / 2))
            c.poly([(X(a0), Y(16)), (X(a0 * .82), z(a0 * .62)), (X(a1 * .82), z(a1 * .62)), (X(a1), Y(16)), (X((a0 + a1) / 2), Y(14.4))], mix('f6f4e8', '9aa07e', abs(k - 1.6) / 4))
            c.line(X(a0), Y(16), X(0), Y(31), .5, '6a6a60')
        c.line(X(20), Y(16), X(0), Y(31), .5, '6a6a60')
        man(c, X(0), Y(53), '66724a', '58643e', 'helmet', '4a5634', arms='down', belt='b0a878', s=.5 * s, stride=2)
    return c

def helicopter():
    c = sky(13, '9aa074')
    c.poly([(34, 26), (92, 30), (92, 38), (36, 30)], grad(0, 26, '8a9668', 0, 38, '4e5a38')); c.poly([(28, 12), (34, 12), (42, 28), (34, 31)], '6a764c')
    c.ell(32, 18, 9, 9, 'c8dce4'); c.ell(32, 18, 1.5, 1.5, '30343a'); c.line(26, 11, 38, 25, 1.2, '4a5058'); c.line(25, 23, 39, 13, 1.2, '4a5058')
    c.poly([(82, 24), (96, 18), (116, 19), (130, 28), (134, 37), (126, 44), (92, 44), (80, 38)], grad(0, 18, '9aa678', 0, 44, '465232'))
    c.poly([(114, 21), (121, 23), (130, 33), (116, 34)], grad(114, 21, 'd8ecf2', 130, 34, '4a7a8e')); c.poly([(99, 22), (111, 21), (112, 34), (99, 34)], grad(99, 21, 'a8ccd8', 112, 34, '3a6070')); c.rect(86, 27, 9, 8, '5a8090')
    c.rect(98, 11, 6, 8, '4a5058'); c.poly([(48, 10), (101, 8.6), (152, 11), (152, 12.6), (101, 11.4), (48, 12)], '3a4048')
    c.line(92, 44, 90, 52, 1.4, '30343a'); c.line(120, 44, 122, 52, 1.4, '30343a'); c.path([(80, 52), (130, 52), (135, 49)], 1.8, '30343a'); c.poly([(94, 40), (114, 40), (118, 43), (114, 46), (94, 46)], '5a5e58'); c.ell(117, 43, 1.6, 2, 'c43a2a')
    c.poly([(70, 57), (140, 56), (120, 59), (84, 59)], '7c835c')
    return c

def missile():
    c = sky(14, 'sea')
    c.poly([(6, 34), (34, 26), (34, 42)], grad(6, 0, 'e2eef2', 34, 0, 'fbe28a')); c.poly([(18, 34), (36, 29), (36, 39)], 'f08a2a')
    c.poly([(36, 28), (122, 27), (134, 30), (140, 34), (134, 38), (122, 40.6), (36, 40)], grad(0, 27, 'fafcfc', 0, 41, '7c878e'))
    c.poly([(122, 27), (134, 30), (140, 34), (134, 38), (122, 40.6)], grad(0, 27, 'e8604a', 0, 41, '7a1e18')); c.rect(116, 27, 3, 13.4, '30363a'); c.rect(46, 28, 2.4, 12.2, '30363a')
    c.poly([(74, 38), (92, 38), (74, 54), (66, 54)], grad(0, 38, '8e99a0', 0, 54, '5a656c')); c.poly([(78, 28), (92, 28), (82, 17), (76, 17)], 'b8c2c8')
    c.poly([(36, 30), (46, 30), (38, 16), (30, 16)], '9aa5ac'); c.poly([(36, 38), (46, 38), (38, 51), (30, 51)], '69747b'); c.poly([(56, 40), (72, 40), (70, 45), (58, 45)], '56616a')
    c.rect(96, 31.6, 12, 1.2, '3a5a8a')
    return c

def stealthfighter():
    c = sky(15)
    c.poly([(18, 52), (60, 24), (96, 12), (146, 32), (110, 36), (84, 40), (62, 54), (56, 45), (40, 48)], '39424c')
    c.poly([(96, 12), (146, 32), (104, 29)], '8b98a5'); c.poly([(60, 24), (96, 12), (104, 29), (76, 35)], '66727f'); c.poly([(18, 52), (60, 24), (76, 35), (50, 42)], '4c5763')
    c.poly([(104, 29), (146, 32), (110, 36), (84, 40), (76, 35)], '2c343d'); c.poly([(94, 17), (106, 19), (118, 25), (106, 26), (97, 23)], 'e0b850'); c.line(104, 18, 106, 26, .8, '2c343d'); c.line(98, 17.4, 99, 24, .8, '2c343d')
    c.poly([(52, 33), (40, 14), (48, 13), (64, 28)], '56616d'); c.poly([(64, 42), (58, 28), (66, 27), (76, 36)], '45505b'); c.poly([(82, 28), (92, 26), (94, 31), (84, 33)], '20262d')
    return c

def stealthbomber():
    c = sky(16)
    c.poly([(12, 40), (78, 16), (90, 13), (100, 17), (150, 46), (136, 48), (118, 42), (108, 49), (92, 42), (80, 52), (62, 44), (46, 50), (32, 42), (22, 45)], grad(40, 14, '7d8995', 80, 52, '2c343d'))
    c.poly([(74, 19), (90, 13), (100, 17), (104, 27), (96, 38), (80, 40), (70, 30)], grad(70, 14, '98a4af', 104, 40, '434d58')); c.poly([(84, 17), (90, 15), (96, 18), (95, 21), (90, 19.6), (85, 21)], '16323e')
    c.poly([(60, 27), (70, 24), (72, 32), (60, 34)], '4a545f'); c.poly([(106, 26), (112, 29), (112, 35), (104, 33)], '4a545f'); c.line(12, 40, 78, 16, .9, 'b0bbc5'); c.line(100, 17, 150, 46, .9, '9aa6b1')
    for a, b in (((40, 33), (46, 44)), ((124, 33), (118, 42))): c.line(*a, *b, .6, '39434d')
    return c

UNITS = [archers, pikemen, explorer, dragoons, engineers, destroyer, alpine, spy, marines, partisans, fieldgun, paratroopers, helicopter, missile, stealthfighter, stealthbomber]

if __name__ == '__main__':
    import sys
    sheet(sys.argv[1], [(W, H, f().small()) for f in UNITS], 4, 2)

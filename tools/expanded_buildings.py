"""The buildings and wonders of Civilization Expanded, seen from the front and a little from the right."""
import math, random
from raster import *

GRASS = ('5a9a4e', '2f6a34')

class Site(Canvas):
    """The ground is 47 wide. A block has a front (x, width), a depth to the upper right, and a height"""
    def lawn(self, col=GRASS, y=48, w=32, d=16, x=1):
        self.poly([(x, y), (x + w, y), (x + w + d, y - d * .62), (x + d, y - d * .62)], grad(x, y, col[0], x + w + d, y - d, col[1])); return self
    def block(self, x, y, w, h, d, front, side=None, top=None):
        side = side or mix(front, '000000', .42); top = top or mix(front, 'ffffff', .4); e = d * .62
        self.poly([(x, y), (x + w, y), (x + w, y - h), (x, y - h)], grad(x, y - h, mix(front, 'ffffff', .12), x, y, mix(front, '000000', .12)))
        self.poly([(x + w, y), (x + w + d, y - e), (x + w + d, y - e - h), (x + w, y - h)], side); self.poly([(x, y - h), (x + w, y - h), (x + w + d, y - h - e), (x + d, y - h - e)], top); return self
    def windows(self, x, y, w, h, nx, ny, col='1c2a34', d=0):
        for j in range(ny):
            for i in range(nx):
                a = x + (i + .22) * w / nx; b = y - h + (j + .25) * h / ny; ww = w / nx * .56; e = -.62 * (a - x) if d else 0; f = -.62 * ww if d else 0
                self.poly([(a, b + e), (a + ww, b + e + f), (a + ww, b + e + f + h / ny * .5), (a, b + e + h / ny * .5)], col)
        return self

new = lambda w=49, h=49: Site(w, h)

def harbour():
    c = new(); c.poly([(0, 48), (34, 48), (49, 39), (16, 39)], grad(0, 39, '2f6fa8', 0, 48, '7fc0e0')); c.path([(4, 46), (14, 45.4), (26, 46.4)], .8, 'd8f0fa')
    c.block(18, 42, 18, 3, 12, 'a89a84'); c.block(20, 39, 12, 8, 8, 'b8583a', top='d88a5c').windows(20, 39, 12, 8, 3, 1, 'f6d878'); c.poly([(20, 31), (32, 31), (40, 26), (30, 22), (22, 25)], '6a3020')
    c.line(38, 38, 38, 12, 1.6, 'd8a030'); c.line(38, 13, 20, 18, 1.4, 'd8a030'); c.line(38, 13, 45, 18, 1.2, 'd8a030'); c.line(38, 8, 38, 13, 1.2, 'd8a030'); c.line(38, 8, 22, 17, .6, '9aa5ac'); c.line(22, 17, 22, 26, .6, 'd0d7db'); c.rect(20, 26, 4, 3, '4a7ab0')
    c.poly([(1, 40), (17, 40), (15, 45), (3, 45)], grad(0, 40, '9a5a30', 0, 45, '4a2814')); c.rect(8.4, 24, 1.2, 16, '5a3a20'); c.poly([(9.6, 25), (17, 37), (9.6, 38)], 'f4ecd4'); c.poly([(8, 27), (2, 38), (8, 38)], 'd8ccaa'); return c

def coastal():
    c = new(); c.lawn(('8a9a60', '4e6a3a')); c.poly([(0, 48), (3, 40), (36, 40), (34, 48)], grad(0, 40, 'a8a498', 0, 48, '5e5a52')); c.poly([(34, 48), (36, 40), (49, 33), (48, 40)], '45423c'); c.poly([(3, 40), (36, 40), (49, 33), (17, 33)], 'c8c4b6')
    for k in range(6): c.line(4 + k * 5.4, 41, 3 + k * 5.4, 47, .5, '6e6a60')
    c.poly([(9, 38), (11, 29), (18, 25), (29, 25), (35, 29), (36, 38)], grad(9, 0, 'd0ccbe', 36, 0, '6e6a60')); c.poly([(12, 33), (24, 33), (24, 36), (12, 36)], '14181a'); c.line(20, 33, 2, 25, 3.4, '2c3236'); c.line(20, 32, 2, 24, 1, '8a959b'); c.line(28, 25, 28, 12, 1, '5a5a50'); c.poly([(28, 12), (38, 14.4), (28, 17)], 'c4342a'); return c

def sewer():
    c = new(); c.lawn(); c.poly([(1, 48), (33, 48), (48, 39), (17, 39)], '9a948a'); 
    for k in range(5): c.line(3 + k * 7, 48, 18 + k * 7, 39, .5, '6e6a60')
    c.block(4, 45, 24, 15, 12, 'b87a5c', top='d8a888')
    for y in range(4): c.line(4, 33 + y * 3.4, 28, 33 + y * 3.4, .5, '7a4630')
    c.ell(16, 42, 8.6, 9, '6e6a60'); c.ell(16, 42, 6.6, 7, '0e1214'); c.poly([(10, 44), (22, 44), (26, 49), (6, 49)], grad(0, 43, '3a7a80', 0, 49, 'a8dcd8')); c.rect(4, 45, 24, .1, '000000')
    for k in range(4): c.line(11.4 + k * 3, 36, 11.4 + k * 3, 44, .8, '56616a')
    c.ell(36, 42, 4.6, 2, '3a3e40'); c.ell(36, 41.6, 3.6, 1.5, '7d8890'); return c

def stock():
    c = new(); c.lawn(('b0a898', '7a7264')); c.block(3, 47, 28, 3, 14, 'd8cfb8'); c.block(5, 44, 24, 17, 12, 'e0d6bc', side='8e846a', top='f0e8d4'); c.rect(5, 29, 24, 15, '5a4e3c')
    for k in range(6): c.rect(5.6 + k * 4.2, 29, 2.4, 15, grad(5.6 + k * 4.2, 0, 'fbf6e6', 8 + k * 4.2, 0, 'b4a88a'))
    c.poly([(3, 29), (17, 20), (31, 29)], grad(0, 20, 'f6eed8', 0, 29, 'c8bc9c')); c.poly([(8, 27.6), (17, 22), (26, 27.6)], 'a89a78'); c.poly([(31, 29), (17, 20), (29, 12.6), (43, 21.6)], '9a8e74'); c.ball(17, 25.4, 2, 'fbe68c', 'a87418')
    c.rect(33, 11, 1, 12, '5a5a50'); c.poly([(34, 11), (43, 13), (34, 16)], '3f8a50'); c.rect(14.6, 34, 4.6, 10, '20180e'); return c

def market():
    c = new(); c.lawn(('8d9296', '5a6064')); c.block(2, 47, 30, 14, 14, 'f0eee6', side='a8a69c', top='d4d8da'); c.rect(4, 38, 26, 8, grad(4, 38, 'bfe2ee', 30, 46, '4a7a90')); 
    for k in range(5): c.rect(4 + k * 5.6, 38, .8, 8, 'f0eee6')
    c.rect(2, 32, 30, 5, 'c4342a'); c.poly([(32, 37), (46, 28.4), (46, 23.4), (32, 32)], '7e1c18')
    for k in range(7): c.rect(5 + k * 3.6, 33.4, 2.4, 2.2, 'fdf8e6')
    c.rect(15, 40, 5, 7, '2a4a58'); c.block(12, 27, 8, 4, 5, 'b0b8bc')
    for x, col in ((3, '3a62a0'), (24, 'd8a030')): c.poly([(x, 47.6), (x, 45.6), (x + 1.6, 44), (x + 5, 44), (x + 7, 45.8), (x + 7, 47.6)], col); c.ell(x + 1.6, 47.8, 1, 1, '18181a'); c.ell(x + 5.4, 47.8, 1, 1, '18181a')
    return c

def police():
    c = new(); c.lawn(); c.block(3, 47, 26, 20, 13, 'c0a07c', side='7a6048', top='d8c4a8').windows(3, 44, 26, 16, 5, 2, '26404e').windows(29, 44, 13, 16, 3, 2, '16262e', 1)
    c.rect(11, 36, 10, 11, 'e8e0d0'); c.rect(13.4, 39, 5.2, 8, '2c3e60'); c.poly([(10, 36), (16, 32), (22, 36)], 'f6f0e2'); c.rect(8, 29.4, 16, 3, '2f5a96'); 
    for k in range(5): c.rect(9.6 + k * 2.8, 30.2, 1.8, 1.4, 'f0f4f8')
    for x in (8.6, 23.4): c.ball(x, 41, 1.7, 'c8e4ff', '2f6fc0')
    c.block(18, 21, 8, 3, 5, '8a9298'); c.line(25, 17, 25, 6, .8, '56616a'); c.line(22, 9, 28, 9, .6, '56616a'); return c

def highways():
    c = new(); c.lawn(); road = '5e646a'
    c.poly([(0, 46), (10, 48), (48, 26), (46, 20)], road); c.path([(3, 46.4), (47, 22)], .8, 'f6f0c8')
    c.poly([(0, 26), (0, 32), (40, 47), (48, 43)], mix(road, '000000', .3)); c.poly([(0, 23), (0, 29), (40, 44.6), (48, 40)], mix(road, 'ffffff', .15)); c.path([(0, 26), (44, 42.4)], .8, 'f6f0c8'); c.path([(0, 22.6), (48, 39.6)], 1, 'd8dcde')
    for x, y in ((10, 33.4), (27, 40)): c.rect(x, y, 3, 8, 'a8aeb2')
    c.arc(30, 27, 13, 7, 170, 372, 3.4, mix(road, 'ffffff', .1))
    for x, y, col in ((6, 27, 'c4342a'), (21, 32.6, 'f0c830'), (33, 37, '4a8ad0'), (38, 25.6, 'f0f4f6'), (14, 40.6, '3f8a50')): c.poly([(x - 2.4, y), (x - 1, y - 2), (x + 2, y - 1.4), (x + 3, y + .8), (x, y + 1.4)], col)
    return c

def airport():
    c = new(); c.lawn(('8fae6a', '4e7a40')); c.poly([(1, 47), (12, 47.6), (48, 38), (42, 36)], '6a7076'); c.path([(6, 46.6), (45, 37)], .8, 'f6f0c8'); c.block(4, 38, 18, 7, 9, 'd4dade', side='8a949a', top='eef2f4').windows(4, 38, 18, 7, 6, 1, '3a7090')
    c.poly([(33, 34), (34, 14), (38, 14), (39.6, 34)], grad(33, 0, 'f0ece0', 39, 0, 'a09a8a')); c.poly([(30, 14), (32, 8), (41, 8), (43, 14)], grad(30, 0, '8ac4dc', 43, 0, '2c5a74')); c.poly([(31, 8), (36.6, 5), (42, 8)], 'c4342a'); c.line(36.6, 5, 36.6, 0, .8, '56616a'); c.rect(30, 14, 13, 1.6, 'd8d4c6')
    c.poly([(8, 43.6), (26, 41), (30, 42), (27, 44), (10, 45.6)], grad(0, 41, 'ffffff', 0, 45, '9aa8b0')); c.poly([(17, 43), (10, 48.6), (14, 48.6), (23, 43)], 'b0bcc4'); c.poly([(9, 44), (5, 38), (8, 38), (13, 43)], 'c4342a'); return c

def sam():
    c = new(); c.lawn(('9a9a6a', '5a6a40')); c.ell(20, 43, 16, 4.6, '7a7452'); c.poly([(8, 44), (30, 44), (34, 40), (13, 40)], '4a5638'); c.block(13, 42, 11, 5, 6, '6e7a50'); c.poly([(17, 37), (24, 37), (22, 28), (18, 28)], '57633f')
    for k in range(3):
        x, y = 12 + k * 6, 34 - k * 1.6; c.line(x, y, x + 17, y - 21, 3, 'e4eaec'); c.line(x + 1, y, x + 18, y - 21, 1, '9aa8b0'); c.poly([(x + 14.8, y - 21.4), (x + 19.4, y - 26), (x + 18.8, y - 19)], 'c4342a'); c.poly([(x - 2, y - 2), (x + 3, y - 4), (x + 1, y + 3)], '7d8890')
    c.arc(41, 30, 5, 5, 100, 260, 2, 'c8d0d4'); c.line(41, 30, 37, 30, .8, '56616a'); c.line(41, 31, 42, 40, 1.4, '56616a'); return c

def lab():
    c = new(); c.lawn(); c.block(3, 47, 27, 15, 13, 'dfe8ec', side='8296a0', top='f4f8fa').windows(3, 46, 27, 13, 6, 3, '3a88a8').windows(30, 46, 13, 13, 3, 3, '1e4c60', 1)
    c.poly([(9, 32), (10, 25), (15, 20), (22, 20), (27, 25), (28, 32)], grad(9, 0, 'eef4f6', 28, 0, '7d929c')); c.poly([(17, 20), (20.6, 20), (21.6, 31), (18, 31)], '18262e'); c.line(19, 28, 28, 14, 2.6, 'c2cbd0')
    c.poly([(33, 25), (35, 14), (39, 14), (41, 25)], 'c8dce4'); c.rect(35.6, 9, 2.8, 6, 'c8dce4'); c.poly([(34, 24), (35, 18), (39, 18), (40.2, 24)], '6fd08a'); c.ell(37, 21, .8, .8, 'eafff0'); return c

def offshore():
    c = new(); c.poly([(0, 47), (33, 48), (49, 40), (15, 38)], grad(0, 38, '2a5f98', 0, 48, '7fc0e0'))
    for x, y in ((10, 46), (30, 46), (40, 41), (18, 40)): c.line(x, y, x, 30, 2, 'd8a030'); c.ell(x, y, 3, 1, 'd8f0fa')
    c.line(10, 44, 30, 34, .8, 'b07c1c'); c.line(10, 34, 30, 44, .8, 'b07c1c'); c.block(6, 33, 27, 4, 13, 'd8a030', side='8a5a14', top='a8aeb2'); c.block(8, 28, 10, 7, 7, 'e8e4da', top='f6f4ee').windows(8, 28, 10, 7, 3, 2, '26404e')
    for s in (-1, 1): c.line(29, 6, 29 + s * 5, 27, 1.2, 'c4342a')
    for k in range(4): c.line(29 - 1.2 * k - 1, 10 + k * 4.6, 29 + 1.2 * k + 2, 14 + k * 4.6, .7, 'e87a60')
    c.line(40, 24, 47, 12, 1.2, '7d8890'); c.poly([(45, 13), (46, 5), (49, 3), (49, 12)], 'f6a030'); c.poly([(46.6, 12), (47.4, 8), (49, 7), (49, 12)], 'fbe68c'); c.ell(17, 22.6, 5, 1.4, '5e646a'); return c

def solar():
    c = new(); c.lawn(('d8c48a', 'a08c54')); 
    for r in range(3):
        for k in range(3):
            x, y = 1 + k * 11 + (2 - r) * 5.4, 47 - (2 - r) * 5.6; c.poly([(x, y), (x + 9, y), (x + 11.4, y - 6), (x + 2.4, y - 6)], grad(x, y - 6, '8ad0f6', x + 9, y, '1c3e84')); c.line(x + 4.5, y, x + 7, y - 6, .5, 'dff2fc'); c.line(x + 1.2, y - 3, x + 10.2, y - 3, .5, 'dff2fc')
    c.poly([(40, 32), (41, 12), (44, 12), (45, 32)], grad(40, 0, 'f0ece0', 45, 0, 'a09a8a')); c.ball(42.5, 10, 4.4, 'ffffff', 'f6c840')
    for k in range(3): c.line(12 + k * 11, 34, 40, 12, .4, 'fbf0b0')
    c.ball(10, 9, 5, 'fff6b0', 'f0a020')
    for k in range(8): a = k * math.pi / 4; c.line(10 + 6.4 * math.cos(a), 9 + 6.4 * math.sin(a), 10 + 8.6 * math.cos(a), 9 + 8.6 * math.sin(a), 1, 'f6c840')
    return c

# Wonders are higher, and have no lawn
def marco():
    c = new(62, 56); c.block(3, 54, 38, 3, 16, 'c8b088'); c.block(6, 51, 32, 13, 13, 'c43a2c', side='7a1c18', top='e88a5c')
    for k in range(5): c.rect(7.6 + k * 7, 39, 2.2, 12, 'f0c860')
    c.rect(19, 42, 6, 9, '2a140c'); 
    for x, y, w, d in ((2, 38, 40, 16), (9, 26, 26, 11)):
        c.poly([(x - 2, y + 1), (x + 5, y - 6), (x + w - 5 + d * .5, y - 6 - d * .3), (x + w + d * .4, y - d * .2), (x + w + 1, y + 2)], grad(0, y - 8, '6ac0a0', 0, y + 2, '1e6450')); c.path([(x - 3, y - 1), (x, y + 1), (x + w, y + 1.6), (x + w + 3, y - 2)], 1.2, 'f0c860')
    c.block(12, 32, 20, 6, 8, 'd8503c', side='8a2018'); 
    for k in range(4): c.rect(14 + k * 5, 27, 2.4, 5, '2a140c')
    c.line(26, 20, 26, 8, 1, 'f0c860'); c.ball(26, 9, 1.8, 'fff0b0', 'b07c1c'); c.rect(52, 14, 1.2, 34, '7a5a34'); c.poly([(53, 14), (61, 17), (53, 24)], 'f0e8d0'); c.poly([(54, 17), (57, 18), (54, 21)], 'c4342a'); return c

def suntzu():
    c = new(64, 50); c.block(2, 48, 42, 4, 17, '9a948a'); c.block(5, 44, 36, 9, 14, 'e8dcc0', side='9a8a68')
    for k in range(6): c.rect(6.6 + k * 6.4, 35, 1.8, 9, '8a2a20')
    c.poly([(0, 36), (9, 26), (45, 25), (62, 27), (46, 37)], grad(0, 25, '7a8a98', 0, 37, '2c3844')); c.path([(-1, 34), (3, 37), (46, 38), (62, 27)], 1.2, 'c8a050')
    for k in range(9): c.line(10 + k * 4, 26, 3 + k * 5, 36, .5, 'a8b4be')
    c.rect(19, 36, 8, 8, '20140c'); c.block(17, 27, 14, 5, 6, 'b8402c'); c.poly([(13, 23), (20, 15), (32, 14.6), (42, 20), (33, 24)], grad(0, 14, '8a9aa8', 0, 24, '2c3844'))
    for x in (50, 57): c.line(x, 46, x, 18, 1, '7a5a34'); c.poly([(x, 18), (x + 6, 20), (x + 5, 28), (x, 27)], 'c4342a')
    return c

def richard():
    c = new(60, 66); c.poly([(4, 64), (40, 64), (58, 53), (20, 53)], '6a8a4a')
    for x, y, h in ((36, 54, 40), (12, 54, 34)): c.block(x, y, 9, h, 6, '9a9a94'); 
    c.block(8, 60, 32, 22, 13, 'b0aea6', side='6a6862', top='8a8880'); 
    for x, y, h in ((3, 62, 38), (33, 62, 42)):
        c.block(x, y, 11, h, 7, 'c4c2ba', side='74726a', top='8a8880')
        for k in range(3): c.rect(x + k * 4.2, y - h - 3, 2.6, 3.2, 'c4c2ba')
        c.rect(x + 4.6, y - h + 8, 1.8, 7, '20201e'); c.rect(x + 4.6, y - h + 22, 1.8, 7, '20201e')
    c.poly([(17, 60), (17, 48), (23.5, 42), (30, 48), (30, 60)], '2a1a10')
    for k in range(4): c.line(18.6 + k * 3.2, 46, 18.6 + k * 3.2, 60, .8, '7a7268')
    for x, y in ((8.6, 24), (38.6, 20)): c.line(x, y, x, y - 16, 1, '5a3a20'); c.poly([(x, y - 16), (x + 13, y - 14), (x + 13, y - 6), (x, y - 7)], 'f8f4ea'); c.line(x + 6, y - 15, x + 6, y - 7, 1.8, 'c4342a'); c.line(x, y - 11, x + 13, y - 10, 1.8, 'c4342a')
    c.poly([(19, 40), (28, 40), (28, 34), (19, 34)], 'c4342a'); c.path([(20, 38), (22, 36), (24, 38), (27, 36)], 1.2, 'f0c830'); return c

def leonardo():
    c = new(66, 56); c.poly([(2, 54), (44, 54), (64, 42), (22, 42)], 'b8a888'); c.block(5, 52, 34, 20, 15, 'd8a870', side='8e6640', top='b0603c'); c.poly([(3, 32), (12, 22), (52, 22), (56, 24), (41, 33)], grad(0, 22, 'd87a50', 0, 33, '8e3a22'))
    for k in range(3): c.poly([(8 + k * 10, 52), (8 + k * 10, 42), (12 + k * 10, 38), (16 + k * 10, 42), (16 + k * 10, 52)], '3a2414')
    c.ell(22, 46, 3, 3, 'c8a050')
    # The flying machine on the roof
    c.poly([(32, 16), (10, 6), (2, 12), (12, 13), (18, 19), (28, 20)], grad(2, 0, 'f6ecc8', 32, 0, 'b89a60')); c.poly([(32, 16), (54, 4), (64, 9), (54, 11), (48, 18), (36, 20)], grad(32, 0, 'c8aa70', 64, 0, 'f6ecc8')); c.path([(2, 12), (10, 6), (32, 16), (54, 4), (64, 9)], 1, '6a4626')
    for a, b in (((32, 16), (12, 13)), ((32, 16), (18, 19)), ((32, 16), (54, 11)), ((32, 16), (48, 18))): c.line(*a, *b, .6, '6a4626')
    c.poly([(29, 14), (35, 14), (34, 26), (30, 26)], '7a5230'); c.line(32, 26, 32, 32, 1, '5a3a20'); return c

def smith():
    c = new(64, 58); c.block(2, 56, 40, 4, 17, 'c8c0ac'); c.block(5, 52, 35, 27, 14, 'b8705a', side='6e3c30', top='d8b098').windows(5, 46, 35, 20, 6, 3, 'f0e8d0').windows(40, 46, 14, 20, 3, 3, 'b8a888', 1)
    c.rect(17, 42, 11, 10, 'f0e8d0'); c.rect(20, 44, 5, 8, '3a2414'); c.rect(4, 24, 37, 2, 'f0e8d0'); c.poly([(14, 25), (22.5, 18), (31, 25)], 'f0e8d0'); c.ball(22.5, 22.4, 2, 'fbe68c', 'a87418')
    c.block(18, 18, 9, 7, 5, 'e8e0cc'); c.poly([(17, 11), (24, 3), (32, 9), (27, 11.6)], '4a8a7a'); c.line(24, 4, 24, 0, .8, 'd8b040')
    for x, y in ((48, 54), (53, 51), (46, 50)): c.block(x, y, 5, 5, 3, 'b08a50')
    c.ball(8, 55, 3, 'c89a5c', '6a4626'); return c

def eiffel():
    c = new(46, 92); c.poly([(2, 90), (34, 90), (44, 83), (14, 83)], '6a9a4e'); g = grad(8, 0, 'c08a5c', 36, 0, '5e3c26')
    L = [(4, 88), (10, 66), (16, 44), (20, 20), (22, 6)]; R = [(40, 88), (34, 66), (28, 44), (25, 20), (23, 6)]
    for P, s in ((L, 1), (R, -1)):
        I = [(P[0][0] + s * 8, 88), (P[1][0] + s * 6, 66), (P[2][0] + s * 3.6, 44), (22.4, 20)]; c.poly(P[:4] + I[::-1], g)
        for k in range(3):
            for j in range(4):
                t, u = j / 4, (j + 1) / 4; a = lambda A, B, q: (A[0] + (B[0] - A[0]) * q, A[1] + (B[1] - A[1]) * q); c.line(*a(P[k], P[k + 1], t), *a(I[k], I[k + 1], u), .5, 'e8c09a')
    c.poly([(19.6, 20), (25.4, 20), (23.2, 5), (21.8, 5)], g); c.arc(22, 88, 11, 17, 180, 360, 1.6, '8e6040')
    for y, w in ((66, 15), (44, 8.6), (20, 4)): c.rect(22.4 - w, y - 2, w * 2, 3, grad(22 - w, 0, 'd8a478', 22 + w, 0, '6e4830'))
    c.line(22.5, 6, 22.5, 0, .9, '6e4830'); return c

def liberty():
    c = new(48, 88); c.poly([(1, 86), (34, 86), (47, 78), (15, 78)], '6a9a4e'); c.block(4, 84, 26, 5, 11, 'b8a888'); c.block(8, 79, 18, 24, 8, 'c8b898', side='857656', top='dccfae'); c.rect(12, 62, 10, 12, 'a89876'); 
    for k in range(3): c.rect(13 + k * 3.2, 64, 1.6, 9, '6e6044')
    a, b = '8ad0b8', '2e7a68'; c.poly([(10, 55), (13, 34), (15, 27), (24, 27), (27, 36), (28, 55)], grad(10, 0, a, 28, 0, b))
    for x0, x1 in ((15, 13), (18, 17), (21, 22), (23, 26)): c.line(x0, 30, x1, 55, .7, '4a9a84')
    c.path([(23, 29), (28, 21), (30, 11)], 3.2, '5aae96'); c.rect(28.4, 8, 3.4, 3.4, 'd8b040'); c.poly([(28, 8), (30, 1), (32.4, 8)], 'f6a030'); c.ball(30.2, 6, 1.6, 'fff6b0', 'f6c840')
    c.path([(15, 30), (11, 37), (15, 41)], 3, a); c.poly([(12, 35), (17, 33), (19, 43), (14, 44)], '9ad8c2'); c.ell(19.6, 22.6, 3.4, 4.2, grad(16, 0, a, 23, 0, b))
    for k in range(7): q = math.pi + k * math.pi / 6; c.line(19.6 + 2.6 * math.cos(q), 20 + 2 * math.sin(q), 19.6 + 7 * math.cos(q), 20 + 6 * math.sin(q), .9, a)
    return c

BUILDINGS = [harbour, coastal, sewer, stock, market, police, highways, airport, sam, lab, offshore, solar]
WONDERS = [marco, suntzu, richard, leonardo, smith, eiffel, liberty]

def icon(c):
    """The small picture in the lists of the city screen: 18 x 10 in front of a blue sky"""
    px = c.small(); rows = [y for y in range(c.h) if any(px[y * c.w + x] is not None for x in range(c.w))]; y0, y1 = rows[0], rows[-1] + 1
    h = y1 - y0
    if c.h > 70:   # a tower is cut above the ground
        y1 = y0 + int(h * .62); h = y1 - y0
    w = min(c.w, h * 1.6); s = shrink(px, c.w, c.h, max(6, min(18, round(10 * c.w / h))) if c.w < h * 1.8 else 18, 10, 0, y0, c.w, h)
    n = len(s) // 10; out = []
    for y in range(10):
        for x in range(18):
            v = s[y * n + x - (18 - n) // 2] if 0 <= x - (18 - n) // 2 < n else None
            out.append(v if v is not None else (85, 255, 255))
    return out

if __name__ == '__main__':
    import sys
    a = [f() for f in BUILDINGS + WONDERS]
    sheet(sys.argv[1], [(c.w, c.h, c.small()) for c in a], 7, 2, (10, 10, 10)); sheet(sys.argv[2], [(18, 10, icon(c)) for c in a], 7, 4, (170, 170, 170))

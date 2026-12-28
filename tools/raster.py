"""A small drawing tool without any libraries: shapes with smooth edges, and PNG files to look at them."""
import math, struct, zlib, random

SS = 3

def hexa(s):
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4)) if isinstance(s, str) else s

def mix(a, b, t):
    a, b = hexa(a), hexa(b)
    t = max(0.0, min(1.0, t))
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))

def grad(x0, y0, a, x1, y1, b):
    """A colour that changes from one point to another"""
    a, b = hexa(a), hexa(b)
    dx, dy = x1 - x0, y1 - y0
    n = float(dx * dx + dy * dy) or 1.0
    return lambda x, y: mix(a, b, ((x - x0) * dx + (y - y0) * dy) / n)

class Canvas:
    def __init__(self, w, h, bg=None):
        self.w, self.h = w, h
        self.W, self.H = w * SS, h * SS
        self.px = [hexa(bg) if bg else None] * (self.W * self.H)
        self.ox = self.oy = 0.0
        self.s = 1.0

    def at(self, ox, oy, s=1.0):
        self.ox, self.oy, self.s = ox, oy, s
        return self

    def _t(self, p):
        return ((p[0] * self.s + self.ox) * SS, (p[1] * self.s + self.oy) * SS)

    def _span(self, y, xa, xb, col):
        i = max(0, int(math.ceil(xa - 0.5)))
        j = min(self.W - 1, int(math.floor(xb - 0.5)))
        row = y * self.W
        if callable(col):
            ly = ((y + 0.5) / SS - self.oy) / self.s
            for x in range(i, j + 1):
                self.px[row + x] = col(((x + 0.5) / SS - self.ox) / self.s, ly)
        else:
            for x in range(i, j + 1):
                self.px[row + x] = col

    def poly(self, pts, col):
        col = col if callable(col) else hexa(col)
        P = [self._t(p) for p in pts]
        lo = max(0, int(min(p[1] for p in P)))
        hi = min(self.H - 1, int(max(p[1] for p in P)) + 1)
        for y in range(lo, hi + 1):
            yy = y + 0.5
            xs = []
            for k in range(len(P)):
                (x0, y0), (x1, y1) = P[k], P[(k + 1) % len(P)]
                if (y0 <= yy) != (y1 <= yy):
                    xs.append(x0 + (yy - y0) * (x1 - x0) / (y1 - y0))
            xs.sort()
            for k in range(0, len(xs) - 1, 2):
                self._span(y, xs[k], xs[k + 1], col)
        return self

    def rect(self, x, y, w, h, col):
        return self.poly([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], col)

    def ell(self, cx, cy, rx, ry, col):
        return self.poly([(cx + rx * math.cos(a * math.pi / 18), cy + ry * math.sin(a * math.pi / 18)) for a in range(36)], col)

    def arc(self, cx, cy, rx, ry, a0, a1, width, col):
        n = 24
        pts = [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]
        return self.path(pts, width, col)

    def line(self, x0, y0, x1, y1, width, col):
        d = math.hypot(x1 - x0, y1 - y0) or 1.0
        nx, ny = -(y1 - y0) / d * width / 2, (x1 - x0) / d * width / 2
        return self.poly([(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)], col)

    def path(self, pts, width, col):
        for a, b in zip(pts, pts[1:]):
            self.line(a[0], a[1], b[0], b[1], width, col)
            if width > 1.5:
                self.ell(b[0], b[1], width / 2, width / 2, col)
        return self

    def ball(self, cx, cy, r, light, dark):
        """A ball with the light from the upper left"""
        light, dark = hexa(light), hexa(dark)
        return self.ell(cx, cy, r, r, lambda x, y: mix(light, dark, math.hypot(x - cx + r * .35, y - cy + r * .35) / (r * 1.3)))

    def speckle(self, x, y, w, h, cols, n, seed, size=1.0):
        r = random.Random(seed)
        for _ in range(n):
            px, py = x + r.random() * w, y + r.random() * h
            q = self._t((px, py))
            i, j = int(q[0]), int(q[1])
            if 0 <= i < self.W and 0 <= j < self.H and self.px[j * self.W + i] is not None:
                self.ell(px, py, size, size, r.choice(cols))
        return self

    def small(self):
        """The finished picture: a list of colours, None where nothing is"""
        out = []
        for y in range(self.h):
            for x in range(self.w):
                c = [self.px[(y * SS + j) * self.W + x * SS + i] for j in range(SS) for i in range(SS)]
                f = [q for q in c if q is not None]
                out.append(tuple(sum(q[k] for q in f) / len(f) for k in range(3)) if len(f) * 2 > len(c) else None)
        return out

def shrink(px, w, h, W, H, x0=0, y0=0, sw=None, sh=None):
    """A smaller version of a part of a picture"""
    sw, sh = sw or w, sh or h
    out = []
    for y in range(H):
        for x in range(W):
            f = []; n = 0
            for j in range(4):
                for i in range(4):
                    a = int(x0 + (x + (i + .5) / 4) * sw / W); b = int(y0 + (y + (j + .5) / 4) * sh / H); n += 1
                    if 0 <= a < w and 0 <= b < h and px[b * w + a] is not None:
                        f.append(px[b * w + a])
            out.append(tuple(sum(q[k] for q in f) / len(f) for k in range(3)) if len(f) * 2 >= n else None)
    return out

def png(path, W, H, rgb):
    raw = b''.join(b'\0' + bytes(rgb[y * W * 3:(y + 1) * W * 3]) for y in range(H))
    c = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + c(b'IHDR', struct.pack('>IIBBBBB', W, H, 8, 2, 0, 0, 0)) + c(b'IDAT', zlib.compress(raw)) + c(b'IEND', b''))

def sheet(path, items, cols, zoom=2, bg=(234, 234, 234)):
    """Several pictures side by side. Each is (width, height, colours)"""
    cw = max(i[0] for i in items) * zoom + 6; ch = max(i[1] for i in items) * zoom + 6
    rows = (len(items) + cols - 1) // cols
    W, H = cw * cols, ch * rows
    buf = bytearray(bytes(int(v) for v in bg) * (W * H))
    for n, (w, h, px) in enumerate(items):
        X, Y = (n % cols) * cw + 3, (n // cols) * ch + 3
        for y in range(h * zoom):
            for x in range(w * zoom):
                c = px[(y // zoom) * w + x // zoom]
                if c is not None:
                    o = ((Y + y) * W + X + x) * 3
                    buf[o:o + 3] = bytes(max(0, min(255, int(v + .5))) for v in c)
    png(path, W, H, buf)

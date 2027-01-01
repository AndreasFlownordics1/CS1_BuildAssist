"""Reads the game's Unity 5.6 files: objects, scripts and their fields. The field order comes from Fields.exe.

Usage: every script here takes the game's Cities_Data folder and the folder with fields.txt as its first two arguments.
"""
import mmap, os, struct, sys

GAME, WORK = sys.argv[1], sys.argv[2]


class Reader:
    def __init__(self, data, at=0, big=False):
        self.d, self.p, self.e = data, at, '>' if big else '<'

    def f(self, fmt):
        v = struct.unpack_from(self.e + fmt, self.d, self.p)
        self.p += struct.calcsize(self.e + fmt)
        return v[0] if len(v) == 1 else v

    def align(self):
        self.p = (self.p + 3) & ~3

    def cstr(self):
        end = self.d.find(b'\0', self.p)
        s = bytes(self.d[self.p:end]).decode('utf-8', 'replace')
        self.p = end + 1
        return s

    def str(self):
        n = self.f('I')
        if n > 5_000_000:
            raise ValueError('string length %d at %d' % (n, self.p))
        s = bytes(self.d[self.p:self.p + n]).decode('utf-8', 'replace')
        self.p += n
        self.align()
        return s

    def pptr(self):
        a, b = self.f('i'), self.f('q')
        return (a, b)


def load_classes():
    classes, now = {}, None
    for line in open(os.path.join(WORK, 'fields.txt'), encoding='utf-8'):
        p = line.rstrip('\n').split('\t')
        if p[0] == 'C':
            now = classes[p[1]] = []
        else:
            now.append((p[1], p[2]))
    return classes


class File:
    def __init__(self, name):
        self.name = name
        self.path = os.path.join(GAME, name)
        h = open(self.path, 'rb')
        self.data = mmap.mmap(h.fileno(), 0, access=mmap.ACCESS_READ)
        r = Reader(self.data, 0, True)
        meta, size, ver, off = r.f('4I')
        big = r.f('B'); r.p += 3
        assert ver == 17, ver
        r.e = '>' if big else '<'
        self.offset = off
        self.unity = r.cstr()
        r.f('i')
        tree = r.f('B')
        assert not tree
        self.types = []
        for _ in range(r.f('i')):
            cid = r.f('i'); r.f('B'); script = r.f('h')
            if cid == 114:
                r.p += 16
            r.p += 16
            self.types.append((cid, script))
        self.objects = {}
        for _ in range(r.f('i')):
            r.align()
            pid = r.f('q'); start, size, t = r.f('IIi')
            self.objects[pid] = (self.types[t][0], start + off, size, self.types[t][1])
        self.scripts = []
        for _ in range(r.f('i')):
            fi = r.f('i'); r.align(); self.scripts.append((fi, r.f('q')))
        self.externals = []
        for _ in range(r.f('i')):
            r.cstr(); r.p += 16; r.f('i')
            self.externals.append(r.cstr())


class Game:
    def __init__(self):
        self.files, self.classes, self._script = {}, load_classes(), {}

    def file(self, name):
        name = os.path.basename(name) if not name.startswith('Resources') else name
        if name == 'unity default resources' or name == 'unity_builtin_extra':
            name = os.path.join('Resources', name)
        if name not in self.files:
            self.files[name] = File(name)
        return self.files[name]

    def follow(self, f, pptr):
        i, pid = pptr
        if pid == 0:
            return None
        if i:
            try:
                f = self.file(f.externals[i - 1])
            except (AssertionError, OSError):
                return None
        return (f, pid) if pid in f.objects else None

    def script(self, f, pptr):
        key = (f.name, pptr)
        if key not in self._script:
            t = self.follow(f, pptr)
            if t is None:
                self._script[key] = None
            else:
                g, pid = t
                r = Reader(g.data, g.objects[pid][1])
                r.str(); r.f('i'); r.p += 16
                cls, ns = r.str(), r.str()
                asm = r.str()
                self._script[key] = ((ns + '.' if ns else '') + cls, asm)
        return self._script[key]

    def value(self, r, kind, depth=0):
        base = kind.split('|')[0]
        if base.startswith('[]'):
            n = r.f('i')
            if n < 0 or n > 2_000_000:
                raise ValueError('array of %d at %d' % (n, r.p))
            inner = base[2:]
            v = []
            for _ in range(n):
                v.append(self.raw(r, inner, depth))
            r.align()
            return v
        v = self.raw(r, base, depth)
        if base in ('Boolean', 'Byte', 'SByte', 'Int16', 'UInt16', 'Char'):
            r.align()
        return v

    def raw(self, r, k, depth):
        if k == 'Boolean': return bool(r.f('B'))
        if k == 'Byte': return r.f('B')
        if k == 'SByte': return r.f('b')
        if k == 'Int16': return r.f('h')
        if k in ('UInt16', 'Char'): return r.f('H')
        if k == 'Int32': return r.f('i')
        if k == 'UInt32': return r.f('I')
        if k == 'Int64': return r.f('q')
        if k == 'UInt64': return r.f('Q')
        if k == 'Single': return r.f('f')
        if k == 'Double': return r.f('d')
        if k == 'String': return r.str()
        if k == 'PPtr': return r.pptr()
        if k == 'Vector2': return r.f('2f')
        if k == 'Vector3': return r.f('3f')
        if k in ('Vector4', 'Quaternion', 'Color', 'Rect'): return r.f('4f')
        if k == 'Color32': return r.f('4B')
        if k == 'RectOffset': return r.f('4i')
        if k == 'LayerMask': return r.f('I')
        if k == 'Bounds': return r.f('6f')
        if k == 'Matrix4x4': return r.f('16f')
        if k == 'AnimationCurve':
            n = r.f('i'); keys = [r.f('4f') for _ in range(n)]; r.f('3i'); return keys
        if k == 'Gradient':
            r.p += 8 * 4 + 16 * 2 + 4; return None
        if k.startswith('{}'):
            if depth > 7:
                return None
            return {n: self.value(r, t, depth + 1) for n, t in self.classes[k[2:]]}
        raise ValueError(k)

    def go(self, f, pid):
        """(name, active, [component ids])"""
        r = Reader(f.data, f.objects[pid][1])
        comps = [r.pptr() for _ in range(r.f('i'))]
        layer = r.f('I'); name = r.str(); r.f('H'); active = bool(r.f('B'))
        return name, active, [c[1] for c in comps]

    def transform(self, f, pid):
        r = Reader(f.data, f.objects[pid][1])
        go = r.pptr(); rot = r.f('4f'); pos = r.f('3f'); scale = r.f('3f')
        kids = [r.pptr()[1] for _ in range(r.f('i'))]
        return dict(go=go[1], rot=rot, pos=pos, scale=scale, kids=kids, father=r.pptr()[1])

    def head(self, f, pid):
        r = Reader(f.data, f.objects[pid][1])
        go = r.pptr(); enabled = r.f('B'); r.align(); script = r.pptr(); name = r.str()
        return r, go, bool(enabled), self.script(f, script), name

    def mono(self, f, pid, strict=True):
        r, go, enabled, script, name = self.head(f, pid)
        out = {'$class': script and script[0], '$go': go[1], '$enabled': enabled, '$name': name}
        if script and script[0] in self.classes:
            for n, k in self.classes[script[0]]:
                out[n] = self.value(r, k)
            left = f.objects[pid][1] + f.objects[pid][2] - r.p
            out['$left'] = left
            if strict and left:
                raise ValueError('%s: %d bytes left' % (script[0], left))
        return out

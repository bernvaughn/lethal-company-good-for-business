"""Check the built mod DLL: it must not define game/framework types, and must reference the real assemblies.

Usage: check_dll.py path/to/GoodForBusiness.dll
Reads the ECMA-335 metadata tables directly (TypeDef and AssemblyRef), so it needs only Python.
"""

import struct
import sys
from pathlib import Path

FORBIDDEN = ("UnityEngine", "Unity.Netcode", "BepInEx", "HarmonyLib", "LethalLib")
REQUIRED = ("BepInEx", "Assembly-CSharp", "LethalLib")

# Every assembly the DLL may reference. An optional mod must never appear here: it is read by reflection, so the
# DLL loads without it. InteractiveTerminalAPI is the one exception. Its calls sit in a NoInlining method that runs
# only when that plugin is loaded.
ALLOWED_EXACT = frozenset(
    {
        "netstandard",
        "mscorlib",
        "BepInEx",
        "0Harmony",
        "Assembly-CSharp",
        "Assembly-CSharp-firstpass",
        "LethalLib",
        "Newtonsoft.Json",
        "DunGen",
        "InteractiveTerminalAPI",
    }
)
ALLOWED_PREFIX = ("UnityEngine.", "Unity.", "System.")

# Row layouts: per table, list of column kinds. S=#Strings, G=#GUID, B=#Blob, 2/4 = fixed,
# and coded index names resolved below.
CODED = {
    "TypeDefOrRef": (2, [0x02, 0x01, 0x1B]),
    "ResolutionScope": (2, [0x00, 0x1A, 0x23, 0x01]),
    "HasConstant": (2, [0x04, 0x08, 0x17]),
    "HasCustomAttribute": (
        5,
        [
            0x06,
            0x04,
            0x01,
            0x02,
            0x08,
            0x09,
            0x0A,
            0x00,
            0x0E,
            0x17,
            0x14,
            0x11,
            0x1A,
            0x1B,
            0x20,
            0x23,
            0x26,
            0x27,
            0x28,
            0x2A,
            0x2C,
            0x2B,
        ],
    ),
    "HasFieldMarshal": (1, [0x04, 0x08]),
    "HasDeclSecurity": (2, [0x02, 0x06, 0x20]),
    "MemberRefParent": (3, [0x02, 0x01, 0x1A, 0x06, 0x1B]),
    "HasSemantics": (1, [0x14, 0x17]),
    "MethodDefOrRef": (1, [0x06, 0x0A]),
    "MemberForwarded": (1, [0x04, 0x06]),
    "Implementation": (2, [0x26, 0x23, 0x27]),
    "CustomAttributeType": (3, [None, None, 0x06, 0x0A, None]),
    "TypeOrMethodDef": (1, [0x02, 0x06]),
}
T = {
    0x00: ["2", "S", "G", "G", "G"],
    0x01: ["ResolutionScope", "S", "S"],
    0x02: ["4", "S", "S", "TypeDefOrRef", "t04", "t06"],
    0x03: ["t04"],
    0x04: ["2", "S", "B"],
    0x05: ["t06"],
    0x06: ["4", "2", "2", "S", "B", "t08"],
    0x07: ["t08"],
    0x08: ["2", "2", "S"],
    0x09: ["t02", "TypeDefOrRef"],
    0x0A: ["MemberRefParent", "S", "B"],
    0x0B: ["2", "HasConstant", "B"],
    0x0C: ["HasCustomAttribute", "CustomAttributeType", "B"],
    0x0D: ["HasFieldMarshal", "B"],
    0x0E: ["2", "HasDeclSecurity", "B"],
    0x0F: ["2", "4", "t02"],
    0x10: ["4", "t04"],
    0x11: ["B"],
    0x12: ["t02", "t14"],
    0x13: ["t14"],
    0x14: ["2", "S", "TypeDefOrRef"],
    0x15: ["t17"],
    0x17: ["2", "S", "B"],
    0x18: ["2", "t06", "HasSemantics"],
    0x19: ["t02", "MethodDefOrRef", "MethodDefOrRef"],
    0x1A: ["S"],
    0x1B: ["B"],
    0x1C: ["2", "MemberForwarded", "S", "t1A"],
    0x1D: ["4", "t04"],
    0x20: ["4", "2", "2", "2", "2", "4", "B", "S", "S"],
    0x21: ["4"],
    0x22: ["4", "4", "4"],
    0x23: ["2", "2", "2", "2", "4", "B", "S", "S", "B"],
    0x24: ["4"],
    0x25: ["4", "4", "4"],
    0x26: ["4", "S", "B"],
    0x27: ["4", "4", "S", "S", "Implementation"],
    0x28: ["4", "4", "S", "Implementation"],
    0x29: ["t02", "t02"],
    0x2A: ["2", "2", "TypeOrMethodDef", "S"],
    0x2B: ["MethodDefOrRef", "B"],
    0x2C: ["t2A", "TypeDefOrRef"],
}
T[0x15] = ["t02", "t17"]
T[0x12] = ["t02", "t14"]
T[0x13] = ["t14"]


def fail(msg):
    print("FAIL:", msg)
    sys.exit(1)


def parse(path):
    d = Path(path).read_bytes()
    pe = struct.unpack_from("<I", d, 0x3C)[0]
    nsec = struct.unpack_from("<H", d, pe + 6)[0]
    optsz = struct.unpack_from("<H", d, pe + 20)[0]
    opt = pe + 24
    magic = struct.unpack_from("<H", d, opt)[0]
    ddir = opt + (96 if magic == 0x10B else 112)
    clr_rva = struct.unpack_from("<I", d, ddir + 14 * 8)[0]
    secs = []
    s = opt + optsz
    for i in range(nsec):
        vsz, va, rsz, rp = (
            struct.unpack_from("<IIII", d, s + 8 + 40 * i - 0 + 0)[0:4]
            if False
            else (0, 0, 0, 0)
        )
        vsz, va, rsz, rp = struct.unpack_from("<IIII", d, s + 40 * i + 8)
        secs.append((va, max(vsz, rsz), rp))

    def off(rva):
        for va, sz, rp in secs:
            if va <= rva < va + sz:
                return rva - va + rp
        fail("bad rva")

    clr = off(clr_rva)
    md = off(struct.unpack_from("<I", d, clr + 8)[0])
    vlen = struct.unpack_from("<I", d, md + 12)[0]
    p = md + 16 + vlen + 2
    ns = struct.unpack_from("<H", d, p)[0]
    p += 2
    streams = {}
    for _ in range(ns):
        o, sz = struct.unpack_from("<II", d, p)
        p += 8
        e = d.index(b"\0", p)
        name = d[p:e].decode()
        p = (e + 4) & ~3
        streams[name] = (md + o, sz)
    t = streams.get("#~") or streams.get("#-")
    base = t[0]
    heap = d[base + 6]
    sizes_str = 4 if heap & 1 else 2
    sizes_guid = 4 if heap & 2 else 2
    sizes_blob = 4 if heap & 4 else 2
    valid = struct.unpack_from("<Q", d, base + 8)[0]
    p = base + 24
    rows = {}
    for i in range(64):
        if valid >> i & 1:
            rows[i] = struct.unpack_from("<I", d, p)[0]
            p += 4

    def idx(tab):
        return 4 if rows.get(tab, 0) >= 65536 else 2

    def coded(name):
        bits, tabs = CODED[name]
        mx = max(rows.get(x, 0) for x in tabs if x is not None)
        return 4 if mx >= (1 << (16 - bits)) else 2

    def width(c):
        if c in ("2", "4"):
            return int(c)
        if c == "S":
            return sizes_str
        if c == "G":
            return sizes_guid
        if c == "B":
            return sizes_blob
        if c.startswith("t"):
            return idx(int(c[1:], 16))
        return coded(c)

    tabs = {}
    for tid in sorted(rows):
        if tid not in T:
            fail(f"unsupported metadata table 0x{tid:02x}")
        cols = [width(c) for c in T[tid]]
        rsize = sum(cols)
        tabs[tid] = (p, cols, rsize, rows[tid])
        p += rsize * rows[tid]

    sbase, _ = streams["#Strings"]

    def string(i):
        a = sbase + i
        return d[a : d.index(b"\0", a)].decode()

    def rd(a, n):
        return int.from_bytes(d[a : a + n], "little")

    def column(tid, row, col):
        start, cols, rsize, _ = tabs[tid]
        a = start + rsize * row + sum(cols[:col])
        return rd(a, cols[col])

    types = []
    for r in range(rows.get(0x02, 0)):
        types.append((string(column(0x02, r, 2)), string(column(0x02, r, 1))))
    refs = [string(column(0x23, r, 6)) for r in range(rows.get(0x23, 0))]
    return types, refs


def check(types, refs):
    """Return a list of problems with the DLL's defined types and assembly references. Empty means OK."""
    problems = []
    bad = [
        f"{ns}.{n}"
        for ns, n in types
        if any(ns == f or ns.startswith(f + ".") for f in FORBIDDEN)
    ]
    if bad:
        problems.append("DLL defines forbidden types (stub leak?): " + ", ".join(bad))
    missing = [r for r in REQUIRED if r not in refs]
    if missing:
        problems.append(
            "DLL is missing assembly references: "
            + ", ".join(missing)
            + f" (has: {', '.join(refs)})"
        )
    extra = sorted(
        {
            r
            for r in refs
            if r not in ALLOWED_EXACT
            and r != "UnityEngine"
            and not r.startswith(ALLOWED_PREFIX)
        }
    )
    if extra:
        problems.append(
            "DLL has a hard reference to an assembly that is not allowed (an optional mod must be read by reflection): "
            + ", ".join(extra)
        )
    return problems


def main():
    if len(sys.argv) != 2:
        fail("usage: check_dll.py <dll>")
    types, refs = parse(sys.argv[1])
    problems = check(types, refs)
    if problems:
        fail("; ".join(problems))
    print(
        f"OK: {len(types)} types defined, none in forbidden namespaces; references include {', '.join(REQUIRED)}; no other assembly is referenced beyond the allow-list"
    )


if __name__ == "__main__":
    main()

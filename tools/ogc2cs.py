#!/usr/bin/env python3
# Aerolume - converts xpopengc (OpenGC) C++ gauge classes to C# against Aerolume.Core.Avionics.OpenGC.
# Copyright (C) 2026 Aerolume contributors. SPDX-License-Identifier: GPL-3.0-or-later
#
# Usage: python3 tools/ogc2cs.py <xpopengc/src/gauges/B737> <out dir> B737PFD B737EICAS B737ISFD ...
# The output keeps each source file's original copyright header. It is a mechanical first pass:
# generated files are then compiled in CI and fixed by hand where C++ and C# semantics differ.
import os
import re
import sys

PTR_TYPES = {'float': 'FltPtr', 'double': 'FltPtr', 'int': 'IntP', 'unsigned char': 'BytePtr', 'char': 'BytePtr'}


def strip_comments_keep_header(src):
    m = re.match(r'\s*/\*.*?\*/', src, re.S)
    header = m.group(0).strip() if m else ''
    return header, src


def find_matching(s, i):
    depth = 0
    in_str = None
    j = i
    while j < len(s):
        ch = s[j]
        if in_str:
            if ch == '\\':
                j += 2
                continue
            if ch == in_str:
                in_str = None
        elif ch in '"\'':
            in_str = ch
        elif s.startswith('//', j):
            j = s.find('\n', j)
            continue
        elif s.startswith('/*', j):
            j = s.find('*/', j) + 2
            continue
        elif ch == '{':
            depth += 1
        elif ch == '}':
            depth -= 1
            if depth == 0:
                return j
        j += 1
    return -1


def header_fields(h_src, cls):
    """Member variables declared in the class body of the header."""
    m = re.search(r'class\s+' + cls + r'\b[^{]*\{', h_src)
    if not m:
        return []
    end = find_matching(h_src, m.end() - 1)
    body = h_src[m.end():end]
    body = re.sub(r'/\*.*?\*/', '', body, flags=re.S)
    body = re.sub(r'//[^\n]*', '', body)
    fields = []
    for line in body.split(';'):
        line = ' '.join(line.split())
        line = re.sub(r'^(public|protected|private)\s*:\s*', '', line)
        if not line or '(' in line or line.startswith('#') or line.startswith('friend'):
            continue
        fm = re.match(r'^(?:static\s+)?(?:const\s+)?(unsigned\s+char|unsigned\s+int|unsigned|long|bool|int|float|double|char|OrderedPair<\w+>)\s*(\*?)\s*(\w+)\s*(\[[^\]]*\])?(\s*\[[^\]]*\])?\s*$', line)
        if fm:
            fields.append((fm.group(1), fm.group(2), fm.group(3), fm.group(4), fm.group(5)))
    return fields


def cs_field(t, ptr, name, arr, arr2):
    base = {'double': 'float', 'unsigned int': 'uint', 'unsigned': 'uint', 'long': 'long', 'unsigned char': 'byte'}.get(t, t)
    if t.startswith('OrderedPair'):
        return f'    protected OrderedPair {name} = new();'
    if ptr:
        return f'    protected {PTR_TYPES.get(t, "FltPtr")} {name} = null!;'
    if t == 'char' and arr:
        return f'    protected CStr {name} = new({arr.strip("[] ") or 64});'
    if arr and arr2:
        a1, a2 = arr.strip('[] '), arr2.strip('[] ')
        return f'    protected {base}[,] {name} = new {base}[{a1}, {a2}];'
    if arr:
        return f'    protected {base}[] {name} = new {base}[{arr.strip("[] ")}];'
    return f'    protected {base} {name};'


def convert_body(body, ptr_names, cls):
    b = body
    # comments are kept; strings protected from replacements by a simple placeholder scheme
    strings = []

    def keep(m):
        strings.append(m.group(0))
        return f'@@S{len(strings) - 1}@@'
    b = re.sub(r'"(?:\\.|[^"\\])*"', keep, b)
    b = re.sub(r"'(?:\\.|[^'\\])'", keep, b)

    b = b.replace('->', '.')
    # navigation database iteration (std::list) -> foreach; C string casts; projection out-params
    b = re.sub(r'\b\w+::iterator\s+\w+\s*;', '', b)
    b = re.sub(r'\b(?:GeographicHash|GeographicObjectList|FixList|NavaidList|AirportList)\s*\*\s*(\w+)\s*=', r'var \1 =', b)
    b = re.sub(r'\blist\s*<\s*(?:OpenGC::)?GeographicObject\s*\*\s*>\s*\*\s*(\w+)\s*=', r'var \1 =', b)
    b = re.sub(r'for\s*\(\s*(\w+)\s*=\s*(\w+)\.begin\(\)\s*;\s*\1\s*!=\s*\2\.end\(\)\s*;\s*\+\+\1\s*\)\s*\{', r'foreach (var \1 in \2) {', b)
    b = re.sub(r'for\s*\(\s*(\w+)\s*=\s*(\w+)\.begin\(\)\s*;\s*\1\s*!=\s*(\w+)\s*;\s*\+\+\1\s*\)\s*\{', r'foreach (var \1 in \2) { if (\1 == \3) break;', b)
    b = re.sub(r'\(\s*\*\s*(\w+)\s*\)\s*\.', r'\1.', b)
    b = re.sub(r'\.c_str\(\)', '', b)
    b = re.sub(r'\(\s*(?:const\s+)?(?:unsigned\s+)?char\s*\*\s*\)', '', b)
    b = re.sub(r'\bcalcLineCircleIntersect\s*\(([^;]*?),\s*&\s*(\w+)\s*,\s*&\s*(\w+)\s*,\s*&\s*(\w+)\s*,\s*&\s*(\w+)\s*\)',
               r'calcLineCircleIntersect(\1, out \2, out \3, out \4, out \5)', b)
    b = re.sub(r'\blonlat2gnomonic\s*\(\s*&?\s*(\w+)\s*,\s*&?\s*(\w+)\s*,\s*&\s*(\w+)\s*,\s*&\s*(\w+)\s*,\s*&?\s*(\w+)\s*,\s*&?\s*(\w+)\s*\)',
               r'lonlat2gnomonic(\1, \2, out \3, out \4, \5, \6)', b)
    b = re.sub(r'\b(GaugeComponent|Gauge)::(Render|OnMouseDown)\s*\(', r'base.\2(', b)
    b = re.sub(r'\bthis\s*\.', 'this.', b)
    b = re.sub(r'\bNULL\b', 'null', b)
    b = re.sub(r'\bstd::', '', b)
    b = re.sub(r'\b(OpenGC::)', '', b)

    # pointer declarations
    def decl(m):
        t, name = m.group(1), m.group(2)
        ptr_names.add(name)
        return f'{PTR_TYPES.get(" ".join(t.split()), "FltPtr")} {name}'
    b = re.sub(r'\b(unsigned\s+char|float|double|int|char)\s*\*\s*(\w+)\s*(?==\s*link_dataref)', decl, b)
    b = re.sub(r'\b(unsigned\s+char|float|double|int)\s*\*\s*(\w+)\s*;', lambda m: decl(m) + ' = null!;', b)
    # multiple pointer declarations: float *a, *b;
    b = re.sub(r'\b(float|int|double)\s*\*\s*(\w+)\s*,\s*\*\s*(\w+)\s*;',
               lambda m: (ptr_names.update([m.group(2), m.group(3)]) or '') + f'{PTR_TYPES[m.group(1)]} {m.group(2)} = null!; {PTR_TYPES[m.group(1)]} {m.group(3)} = null!;', b)

    # *(p + n) -> p[n], only for real pointers (not multiplications like x*(a+b))
    b = re.sub(r'\*\s*\(\s*(\w+)\s*\+\s*([^()]+?)\s*\)', lambda m: f'{m.group(1)}[{m.group(2)}]' if m.group(1) in ptr_names else m.group(0), b)

    # object pointers: Foo* x = new Foo(...)  /  Foo *x;
    b = re.sub(r'\b([A-Z]\w+)\s*\*\s*(\w+)\s*=\s*new\b', r'var \2 = new', b)
    b = re.sub(r'\bGLUquadric\s*\*\s*(\w+)\s*;', r'GLUquadric \1 = null!;', b)
    b = re.sub(r'\b(CircleEvaluator|RREvaluator)\s+(\w+)\s*;', r'\1 \2 = new();', b)
    b = re.sub(r'\bGauge\s*::\s*', 'base.', b)

    # dereferences of known pointer names
    for name in sorted(ptr_names, key=len, reverse=True):
        b = re.sub(r'\*\s*' + re.escape(name) + r'\b(?!\s*\[)', name + '.V', b)
    # int-as-bool tests on pointer values: if (x.V) / !x.V
    b = re.sub(r'!\s*(\w+)\.V\b(?!\s*[=!<>])', r'(\1.V == 0)', b)
    b = re.sub(r'\b(if|while)\s*\(\s*(\w+)\.V\s*\)', r'\1 (\2.V != 0)', b)

    # character buffers -> strings
    b = re.sub(r'\b(?:static\s+)?char\s+(\w+)\s*\[\s*(\w*)\s*\]\s*(?:=\s*@@S\d+@@\s*)?;', lambda m: f'CStr {m.group(1)} = new({m.group(2) or 64});', b)
    b = re.sub(r'&\s*(\w+)\s*\[\s*0\s*\]', r'\1', b)
    b = re.sub(r'\bmemset\s*\(\s*(\w+)\s*,\s*0\s*,\s*sizeof\s*\([^)]*\)\s*\)', r'\1.Clear()', b)
    b = re.sub(r'\bconst\s+char\s*\*\s*(\w+)', r'string \1', b)
    b = re.sub(r'\bchar\s*\*\s*(\w+)\s*=', r'string \1 =', b)
    b = re.sub(r'\bsnprintf\s*\(\s*(\w+)\s*,\s*sizeof\s*\(\s*\w+\s*\)\s*,', r'\1 = sprintf(', b)
    b = re.sub(r'\bsnprintf\s*\(\s*(\w+)\s*,\s*\w+\s*,', r'\1 = sprintf(', b)
    b = re.sub(r'\bsprintf\s*\(\s*(\w+)\s*,', r'\1 = sprintf(', b)
    b = re.sub(r'\bstrcpy\s*\(\s*(\w+)\s*,\s*([^;]+?)\)\s*;', r'\1 = \2;', b)
    b = re.sub(r'\bstrcat\s*\(\s*(\w+)\s*,\s*([^;]+?)\)\s*;', r'\1 += \2;', b)
    b = re.sub(r'\bstrlen\s*\(\s*(\w+)\s*\)', r'\1.Length', b)

    # arrays
    b = re.sub(r'\b(float|int|double)\s+(\w+)\s*\[\s*(\w+)\s*\]\s*=\s*\{', lambda m: f'{ "float" if m.group(1) == "double" else m.group(1)}[] {m.group(2)} = {{', b)
    b = re.sub(r'\b(float|int|double)\s+(\w+)\s*\[\s*(\w+)\s*\]\s*;', lambda m: f'{ "float" if m.group(1) == "double" else m.group(1)}[] {m.group(2)} = new { "float" if m.group(1) == "double" else m.group(1)}[{m.group(3)}];', b)

    # numeric types: everything is single precision in the port
    b = re.sub(r'\bdouble\b', 'float', b)
    b = re.sub(r'\(\s*float\s*\)', '(float)', b)
    b = re.sub(r'\bunsigned\s+int\b', 'uint', b)
    b = re.sub(r'\bGLfloat\b', 'float', b)
    b = re.sub(r'\bGLdouble\b', 'float', b)
    b = re.sub(r'\bGLint\b', 'int', b)
    # float literals: 1.0 / .5 / 2. / 1e3 -> f suffix
    b = re.sub(r'(?<![\w.@])(\d+\.\d*(?:[eE][+-]?\d+)?|\.\d+(?:[eE][+-]?\d+)?|\d+[eE][+-]?\d+)(?![\w.@])', r'\1f', b)
    b = re.sub(r'(\d)f[fF]\b', r'\1f', b)
    b = re.sub(r'(?<![\w.])(\d+)\.[fF]\b', r'\1.0f', b)
    b = re.sub(r'(?<![\w.])(\d+\.\d+)F\b', r'\1f', b)

    # constants and misc
    b = re.sub(r'\bconst\s+int\b', 'const int', b)
    b = re.sub(r'\bstatic\s+const\b', 'const', b)
    b = re.sub(r'\bbool\s+(\w+)\s*\[', r'bool[] \1 = new bool[', b)
    b = re.sub(r'\b(\w+)\.SetSize\(', r'\1.SetSize(', b)

    # C++ function-style casts: float(x) -> (float)(x)
    b = re.sub(r'(?<![\w.])(float|int)\(', r'(\1)(', b)
    # line continuations
    b = re.sub(r'\\[ \t]*\n', '\n', b)
    # degree-sign fix-up loops over a char buffer
    b = re.sub(r'for\s*\(\s*long\s+uint\s+i\s*=\s*0\s*;\s*i\s*<\s*sizeof\s*\(\s*(\w+)\s*\)\s*;\s*i\+\+\s*\)\s*\{[^{}]*\}',
               r'\1 = \1.ToString().Replace((char)61, (char)176).Replace((char)96, (char)176);', b)
    b = re.sub(r'\blong\s+uint\b', 'int', b)

    def init_decl(m):
        t, names = m.group(1), [n.strip() for n in m.group(2).split(',')]
        zero = {'bool': 'false'}.get(t, '0')
        return m.group(0)[:m.start(1) - m.start(0)] + ' '.join(f'{t} {n} = {zero};' for n in names)
    b = re.sub(r'(?m)^[ \t]*(float|int|bool|uint|long)\s+(\w+(?:\s*,\s*\w+)*)\s*;', init_decl, b)
    int_names = set(re.findall(r'\bint\s+(\w+)\s*=', b)) | set(re.findall(r'\bint\s+(\w+)\s*;', b))
    other_names = set(re.findall(r'\b(?:float|bool|uint|long|var|string|CStr)\s+(\w+)\s*[=;,)]', b))
    int_names -= other_names
    int_names -= set(re.findall(r'for\s*\(\s*int\s+(\w+)', b))      # loop counters stay untouched
    b = re.sub(r'(?<!for \()\bint\s+(\w+)\s*=\s*(?!\(int\)\(|link_dataref|new\b|\{|0;|-?\d+;)([^;]+);', r'int \1 = (int)(\2);', b)
    for n in sorted(int_names, key=len, reverse=True):
        b = re.sub(r'(?<![\w.])(' + re.escape(n) + r')\s*=\s*(?![=(])(?!\(int\)\(|-?\d+;)([^;]+);', r'\1 = (int)(\2);', b)

    # restore strings
    b = re.sub(r'@@S(\d+)@@', lambda m: strings[int(m.group(1))], b)
    return b


def fix_scopes(b):
    # C++ allows an inner for-loop to redeclare a name used outside it; C# does not.
    outer = set(re.findall(r'(?<!for \()\b(?:float|int|bool)\s+(\w+)\s*=', b))
    out, i = [], 0
    for m in re.finditer(r'for\s*\(\s*int\s+(\w+)\s*=', b):
        name = m.group(1)
        if name not in outer or m.start() < i:
            continue
        brace = b.find('{', m.end())
        semi_close = b.find(')', m.end())
        close = find_matching(b, brace) if brace != -1 else -1
        if close == -1:
            continue
        seg = re.sub(r'\b' + re.escape(name) + r'\b', name + '_l', b[m.start():close + 1])
        out.append(b[i:m.start()]); out.append(seg); i = close + 1
    out.append(b[i:])
    b = ''.join(out)
    seen = set()
    def dedupe(m):
        n = m.group(1)
        if n in seen:
            return f'{n} = new();'
        seen.add(n)
        return m.group(0)
    return re.sub(r'\bCircleEvaluator\s+(\w+)\s*=\s*new\(\);', dedupe, b)


def hoist_statics(body):
    """C++ static locals become instance fields."""
    hoisted = []

    def repl(m):
        hoisted.append(m.group(1).strip() + ';')
        return ''
    body = re.sub(r'^\s*static\s+(?!const)([^;]+);', repl, body, flags=re.M)
    return body, hoisted


def convert_file(cpp_path, h_path, out_dir):
    src = open(cpp_path, encoding='latin-1').read()
    h_src = open(h_path, encoding='latin-1').read() if os.path.exists(h_path) else ''
    header, _ = strip_comments_keep_header(src)
    cls = os.path.splitext(os.path.basename(cpp_path))[0].replace('ogc', '', 1)
    base = 'GaugeComponent'
    bm = re.search(r'class\s+' + cls + r'\s*:\s*public\s+(\w+)', h_src)
    if bm:
        base = bm.group(1)

    methods = []
    extra_fields = []
    ptr_names = set()
    fields = header_fields(h_src, cls)
    for t, ptr, name, arr, arr2 in fields:
        if ptr:
            ptr_names.add(name)

    # free functions and methods: find "ret? Class::Name(args) {"
    for m in re.finditer(r'(?:^|\n)\s*((?:[\w:<>\*&]+\s+)*?)(' + cls + r')\s*::\s*(~?\w+)\s*\(([^)]*)\)\s*(?:const\s*)?\{', src):
        ret, name, args = m.group(1).strip(), m.group(3), m.group(4)
        open_brace = m.end() - 1
        close = find_matching(src, open_brace)
        body = src[open_brace + 1:close]
        if name.startswith('~'):
            continue
        body, hoisted = hoist_statics(body)
        body = fix_scopes(convert_body(body, ptr_names, cls))
        extra_fields += [convert_body(h, ptr_names, cls) for h in hoisted]
        cargs = convert_body(args, ptr_names, cls).replace('const ', '')
        cargs = re.sub(r'\bchar\s*\*\s*(\w+)', r'string \1', cargs)
        if name == cls:
            sig = f'    public {cls}({cargs})'
        elif name == 'Render' and not cargs.strip():
            sig = '    public override void Render()'
        elif name == 'OnMouseDown':
            sig = f'    public override void OnMouseDown({cargs})'
        else:
            r = convert_body(ret, ptr_names, cls).replace('virtual', '').replace('inline', '').strip() or 'void'
            r = re.sub(r'\bchar\s*\*', 'string', r)
            sig = f'    public {r} {name}({cargs})'
        methods.append(sig + '\n    {' + body + '}\n')

    lines = []
    lines.append('// Ported to C# for Aerolume from xpopengc (part of xpcockpit, https://github.com/retostockli/xpcockpit).')
    lines.append('// The original copyright notice and licence are reproduced below; the port is GPL-3.0-or-later.')
    lines.append('// SPDX-License-Identifier: GPL-3.0-or-later')
    lines.append(header)
    lines.append('#pragma warning disable CS0162, CS0168, CS0219, CS0414, CS0649, CS0169, CS8618, CS8625, CS8600, CS8602, CS8604, IDE0059')
    lines.append('using Aerolume.Core.Avionics.OpenGC;')
    lines.append('using static Aerolume.Core.Avionics.OpenGC.GL;')
    lines.append('using static Aerolume.Core.Avionics.OpenGC.CMath;')
    lines.append('using static Aerolume.Core.Avionics.OpenGC.DataRefs;')
    lines.append('using static Aerolume.Core.Avionics.OpenGC.OgcUtil;')
    lines.append('')
    lines.append('namespace Aerolume.Core.Avionics.B737;')
    lines.append('')
    lines.append(f'public class {cls} : {base}')
    lines.append('{')
    for t, ptr, name, arr, arr2 in fields:
        if name in ('m_Font',):
            continue
        lines.append(cs_field(t, ptr, name, arr, arr2))
    for f in extra_fields:
        lines.append('    ' + f)
    lines.append('')
    lines.extend(methods)
    lines.append('}')
    out = '\n'.join(lines) + '\n'
    os.makedirs(out_dir, exist_ok=True)
    open(os.path.join(out_dir, cls + '.cs'), 'w').write(out)
    return cls


def main():
    src_root, out_root = sys.argv[1], sys.argv[2]
    for d in sys.argv[3:]:
        din = os.path.join(src_root, d)
        for f in sorted(os.listdir(din)):
            if f.endswith('.cpp'):
                cls = convert_file(os.path.join(din, f), os.path.join(din, f[:-4] + '.h'), os.path.join(out_root, d))
                print('converted', d, cls)


if __name__ == '__main__':
    main()

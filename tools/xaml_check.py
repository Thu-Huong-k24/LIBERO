#!/usr/bin/env python3
"""Kiểm tra tĩnh XAML của LIBERO (không thay thế việc build WPF).
Usage: xaml_check.py <repo_root> [view_glob_substring...]"""
import re, sys, glob, os
import xml.etree.ElementTree as ET
root = sys.argv[1]
only = sys.argv[2:]
errs, warns = [], []
def rd(p): return open(p, encoding='utf-8-sig').read()

# --- resource keys
keys = set()
for p in glob.glob(f'{root}/**/*.xaml', recursive=True):
    t = rd(p)
    keys |= set(re.findall(r'x:Key="([^"]+)"', t))
    for m in re.finditer(r'<Style\s+TargetType="([^"]+)"(?![^>]*x:Key)', t):
        keys.add(m.group(1))
icons = set(re.findall(r'x:Key="Icon\.([^"]+)"', rd(f'{root}/Resources/Icons.xaml') + rd(f'{root}/Resources/Icons.Extra.xaml')))

# --- C# member index: class name -> set of member names, base
members, bases = {}, {}
for p in glob.glob(f'{root}/**/*.cs', recursive=True):
    t = rd(p)
    for m in re.finditer(r'(?:public|internal)\s+(?:abstract\s+|sealed\s+|static\s+|partial\s+)*(?:class|record)\s+(\w+)(?:\([^)]*\))?\s*(?::\s*([\w<>, .]+?))?\s*(?:\{|where|$)', t, re.M):
        pass
    for m in re.finditer(r'(?:class|record)\s+(\w+)\s*(?:\([^)]*\))?\s*:\s*(\w+)', t):
        bases.setdefault(m.group(1), set()).add(m.group(2))
    # crude: attribute members to every class declared in the file
    names = re.findall(r'(?:class|record)\s+(\w+)', t)
    props = set(re.findall(r'public\s+(?:static\s+|override\s+|virtual\s+|abstract\s+)*[\w<>\[\]?,. ]+?\s+(\w+)\s*(?:\{|=>|;|=)', t))
    for n in names: members.setdefault(n, set()).update(props)
def all_members(cls, seen=None):
    seen = seen or set()
    if cls in seen: return set()
    seen.add(cls)
    r = set(members.get(cls, set()))
    for b in bases.get(cls, ()): r |= all_members(b, seen)
    return r

# --- DataTemplate: view class -> VM class
vm_of = {}
dt = rd(f'{root}/Resources/DataTemplates.xaml')
for m in re.finditer(r'DataType="\{x:Type \w+:(\w+)\}">\s*<\w+:(\w+)\s*/>', dt):
    vm_of[m.group(2)] = m.group(1)

for p in sorted(glob.glob(f'{root}/Views/**/*.xaml', recursive=True)):
    if only and not any(o in p for o in only): continue
    t = rd(p)
    rel = os.path.relpath(p, root)
    try: ET.fromstring(t)
    except ET.ParseError as e: errs.append(f'{rel}: XML lỗi {e}'); continue
    cls = re.search(r'x:Class="([^"]+)"', t)
    if cls:
        short = cls.group(1).split('.')[-1]
        cs = p + '.cs'
        if not os.path.exists(cs): errs.append(f'{rel}: thiếu code-behind')
        else:
            c = rd(cs)
            if f'partial class {short}' not in c or 'InitializeComponent' not in c: errs.append(f'{rel}: code-behind không khớp {short}')
            ns = re.search(r'namespace\s+([\w.]+)', c)
            if ns and f'{ns.group(1)}.{short}' != cls.group(1): errs.append(f'{rel}: namespace code-behind {ns.group(1)} ≠ {cls.group(1)}')
    for m in re.finditer(r'\{(?:StaticResource|DynamicResource)\s+([^\s}]+)\}', t):
        k = m.group(1)
        if k not in keys and not k.startswith('MaterialDesign') and not k.startswith('md:'):
            errs.append(f'{rel}: resource không tồn tại: {k}')
    for m in re.finditer(r'<controls:Icon[^>]*Kind="([^"]+)"', t):
        if m.group(1) not in icons and not m.group(1).startswith('{'): errs.append(f'{rel}: icon không tồn tại: {m.group(1)}')
    for m in re.finditer(r'IconKind="([^"]+)"', t):
        if m.group(1) not in icons: errs.append(f'{rel}: IconKind không tồn tại: {m.group(1)}')
    for m in re.finditer(r'xmlns:(\w+)="clr-namespace:([\w.]+)"', t):
        d = os.path.join(root, m.group(2).replace('LIBERO.', '', 1).replace('.', '/'))
        if not os.path.isdir(d): errs.append(f'{rel}: namespace {m.group(2)} không có thư mục')
    vm = vm_of.get(os.path.basename(p)[:-5])
    if vm:
        mem = all_members(vm)
        # bỏ qua binding nằm trong DataTemplate con / RelativeSource / ElementName (ngữ cảnh khác)
        stripped = re.sub(r'<DataGrid\.Columns>.*?</DataGrid\.Columns>|<DataGridTemplateColumn\b.*?</DataGridTemplateColumn>|<DataTemplate>.*?</DataTemplate>', '', t, flags=re.S)
        for m in re.finditer(r'\{Binding\s+(?:Path=)?([A-Za-z_]\w*)', stripped):
            b = m.group(1)
            # đọc hết biểu thức Binding (đếm ngoặc lồng) để bỏ qua binding tới phần tử khác / tổ tiên
            depth, k = 0, m.start()
            while k < len(stripped):
                depth += (stripped[k] == '{') - (stripped[k] == '}')
                k += 1
                if depth == 0: break
            expr = stripped[m.start():k]
            if 'ElementName=' in expr or 'RelativeSource' in expr: continue
            if b != 'DataContext' and b not in mem: errs.append(f'{rel}: Binding "{b}" không có trong {vm}')
    else:
        warns.append(f'{rel}: không tìm thấy ViewModel trong DataTemplates (bỏ qua kiểm tra binding)')
for e in errs: print('LỖI ', e)
for w in warns: print('CHÚ Ý', w)
print(f'XAML check: {len(errs)} lỗi, {len(warns)} chú ý')
sys.exit(1 if errs else 0)

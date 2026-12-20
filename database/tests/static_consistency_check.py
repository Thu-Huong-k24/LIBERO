#!/usr/bin/env python3
"""
LIBERO static consistency check (no database required).

Cross-checks, by parsing the files:
  1. SQL schema  <->  EF Core entities + AppDbContext  (tables, snake_case columns, nullability, CLR type, max length, precision,
     SQL default vs HasDefaultValueSql)
  2. SQL schema  ->   seed script (table/column names, column counts, ON CONFLICT targets)
  3. SQL schema  ->   validation + repair scripts (every alias.column reference resolves)
  4. SQL schema  <->  ERD (tables), mapping CSV (tables), README table list
  5. Seed config keys <-> Contracts business parameter names and CHECK constraint key lists

It does NOT compile C# and does NOT run PostgreSQL. Exit code 0 = no inconsistency found.
"""
import csv, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))  # .../database
PKG = os.path.dirname(ROOT)
P = lambda *a: os.path.join(PKG, *a)
ISSUES, CHECKS = [], 0


def rd(p):
    with open(p, encoding='utf-8-sig') as f:
        return f.read()


def ok(cond, msg):
    global CHECKS
    CHECKS += 1
    if not cond:
        ISSUES.append(msg)


def strip_sql_comments(s):
    return re.sub(r'--[^\n]*', '', s)


def split_top(body):
    parts, depth, cur, q = [], 0, '', False
    for ch in body:
        if ch == "'":
            q = not q
        if not q:
            if ch == '(':
                depth += 1
            elif ch == ')':
                depth -= 1
            elif ch == ',' and depth == 0:
                parts.append(cur.strip()); cur = ''; continue
        cur += ch
    if cur.strip():
        parts.append(cur.strip())
    return parts


def parse_schema():
    sql = strip_sql_comments(rd(P('database', 'scripts', '0001_init_schema.sql')))
    tables = {}
    for m in re.finditer(r'CREATE TABLE IF NOT EXISTS (\w+) \((.*?)\n\);', sql, re.S):
        name, body = m.group(1), m.group(2)
        cols, cons = {}, []
        for part in split_top(body):
            if re.match(r'(?i)(CONSTRAINT|PRIMARY KEY|UNIQUE|CHECK|FOREIGN KEY)\b', part):
                cons.append(part); continue
            cm = re.match(r'(\w+)\s+([A-Z]+(?:\(\d+(?:,\d+)?\))?)(.*)', part, re.S)
            if not cm:
                ISSUES.append('cannot parse column definition: ' + part[:60]); continue
            cname, ctype, rest = cm.groups()
            cols[cname] = dict(type=ctype, notnull=bool(re.search(r'NOT NULL|PRIMARY KEY', rest)) , rest=rest.strip(),
                               default=(re.search(r'DEFAULT\s+(.+?)(?:\s+(?:CHECK|REFERENCES|PRIMARY|NOT|UNIQUE)\b|$)', rest, re.S).group(1).strip()
                                        if 'DEFAULT' in rest else None))
        tables[name] = dict(cols=cols, cons=cons)
    return sql, tables


SQL, TABLES = parse_schema()
ok(len(TABLES) == 16, 'schema should define 16 tables, found %d' % len(TABLES))

# ---------------------------------------------------------------- 1. EF
ent_dir = P('src', 'LIBERO.Api', 'Data', 'Entities')
cfg_dir = P('src', 'LIBERO.Api', 'Data', 'Configurations')
ents = '\n'.join(
    rd(os.path.join(ent_dir, fn))
    for fn in sorted(os.listdir(ent_dir))
    if fn.endswith('.cs')
)
cfg_src = '\n'.join(
    rd(os.path.join(cfg_dir, fn))
    for fn in sorted(os.listdir(cfg_dir))
    if fn.endswith('.cs')
)
ctx = rd(P('src', 'LIBERO.Api', 'Data', 'LiberoDbContext.cs'))
snake = lambda n: re.sub(r'(?<=[a-z0-9])([A-Z])', r'_\1', n).lower()
CLR = {'long': 'BIGINT', 'int': 'INTEGER', 'short': 'SMALLINT', 'bool': 'BOOLEAN', 'decimal': 'NUMERIC', 'DateTimeOffset': 'TIMESTAMPTZ',
       'DateOnly': 'DATE', 'IPAddress': 'INET'}
ENUM_CLR = {'UserRole', 'UserStatus', 'CopyCondition', 'CopyStatus', 'ReservationStatus', 'ReturnCondition', 'LoanStatus', 'FineType', 'FineStatus', 'NotificationType', 'EmailStatus'}

cfg_blocks = {}
for cm in re.finditer(r'class \w+ : IEntityTypeConfiguration<(\w+)>\s*\{(.*?)\n\}', cfg_src, re.S):
    cfg_blocks[cm.group(1)] = cm.group(2)

class_tables = {}
for cls, block in cfg_blocks.items():
    tm = re.search(r'b\.ToTable\("(\w+)"', block)
    if tm:
        class_tables[cls] = tm.group(1)

ok(len(class_tables) == 16, 'EF configurations should map 16 entities, found %d' % len(class_tables))
dbsets = re.findall(r'DbSet<(\w+)>', ctx)
ok(sorted(dbsets) == sorted(class_tables), 'DbSet<> list differs from mapped entities: dbsets=%s mapped=%s' % (sorted(set(dbsets) - set(class_tables)), sorted(set(class_tables) - set(dbsets))))
ok('SetColumnName(ToSnakeCase' in ctx, 'LiberoDbContext must apply explicit snake_case column names')
ok('UseSnakeCaseNamingConvention' not in ctx and 'EFCore.NamingConventions' not in ctx, 'LiberoDbContext must not depend on a naming-convention package')

for m in re.finditer(r'public (?:sealed )?class (\w+)\s*\{(.*?)\n\}', ents, re.S):
    cls, body = m.groups()
    if cls not in class_tables:
        continue
    table = class_tables[cls]
    ok(table in TABLES, 'entity %s maps to unknown table %s' % (cls, table))
    if table not in TABLES:
        continue
    cols = TABLES[table]['cols']
    props = {}
    for pm in re.finditer(r'public (?:required )?([\w<>?\.]+) (\w+) \{ get; set; \}(?: = ([^;]+);)?', body):
        ptype, pname, init = pm.groups()
        base = ptype.rstrip('?').split('.')[-1]
        # Skip EF navigation properties (entity references & collections)
        if base in class_tables or base.startswith('List<') or base.startswith('ICollection<'):
            continue
        props[snake(pname)] = (ptype, pname, init)
    ok(set(props) == set(cols), '%s <-> %s column mismatch: only in C# %s; only in SQL %s' % (cls, table, sorted(set(props) - set(cols)), sorted(set(cols) - set(props))))
    eb = cfg_blocks.get(cls, '')
    for col, (ptype, pname, init) in props.items():
        if col not in cols:
            continue
        c = cols[col]
        base = ptype.rstrip('?').split('.')[-1]
        nullable_clr = ptype.endswith('?')
        if base == 'string' and init == 'null!':
            nullable_clr = False
        # CLR type vs SQL type
        sqlbase = c['type'].split('(')[0]
        if base == 'string' or base in ENUM_CLR:
            ok(sqlbase in ('VARCHAR', 'TEXT', 'JSONB'), '%s.%s: %s vs %s' % (cls, pname, base, c['type']))
        else:
            ok(CLR.get(base) == sqlbase, '%s.%s: CLR %s vs SQL %s' % (cls, pname, base, c['type']))
        # nullability (composite-key columns are NOT NULL by PK table constraint)
        sql_notnull = c['notnull'] or bool(re.search(r'PRIMARY KEY \(([^)]*\b%s\b[^)]*)\)' % col, ' '.join(TABLES[table]['cons'])))
        if base == 'string' and init is not None and init != 'null!':
            nullable_clr = False  # initialised to a non-null literal
        ok(nullable_clr == (not sql_notnull), '%s.%s nullability: C# %s, SQL NOT NULL=%s' % (cls, pname, 'nullable' if nullable_clr else 'required', sql_notnull))
        # max length
        if sqlbase == 'VARCHAR':
            n = int(re.search(r'\((\d+)\)', c['type']).group(1))
            ml = re.search(r'b\.Property\(x => x\.%s\)[^;]*\.HasMaxLength\((\d+)\)' % pname, eb)
            ok(ml is not None and int(ml.group(1)) == n, '%s.%s: SQL VARCHAR(%d) but HasMaxLength=%s' % (cls, pname, n, ml.group(1) if ml else 'missing'))
        if sqlbase == 'NUMERIC':
            pr = re.search(r'\((\d+),(\d+)\)', c['type'])
            hp = re.search(r'b\.Property\(x => x\.%s\)[^;]*\.HasPrecision\((\d+), (\d+)\)' % pname, eb)
            ok(hp is not None and hp.groups() == pr.groups(), '%s.%s: SQL %s but HasPrecision=%s' % (cls, pname, c['type'], hp.groups() if hp else 'missing'))
        if sqlbase in ('JSONB', 'INET'):
            ok(re.search(r'b\.Property\(x => x\.%s\)[^;]*HasColumnType\("%s"\)' % (pname, sqlbase.lower()), eb) is not None, '%s.%s needs HasColumnType("%s")' % (cls, pname, sqlbase.lower()))
        # defaults: timestamptz columns with CURRENT_TIMESTAMP must be DefaultNow() / HasDefaultValueSql in EF
        if c['default'] and 'CURRENT_TIMESTAMP' in c['default'] and sqlbase == 'TIMESTAMPTZ':
            ok(re.search(r'b\.Property\(x => x\.%s\)[^;]*(DefaultNow\(\)|HasDefaultValueSql\()' % pname, eb) is not None, '%s.%s: SQL DEFAULT CURRENT_TIMESTAMP but EF has no DefaultNow()/HasDefaultValueSql' % (cls, pname))
        if c['default'] and 'nextval' in c['default']:
            seq = re.search(r"nextval\('(\w+)'\)", c['default']).group(1)
            ok(re.search(r'b\.Property\(x => x\.%s\)[^;]*HasDefaultValueSql\([^;]*(%s|SequenceNames\.\w+)' % (pname, seq), eb, re.S) is not None, '%s.%s: sequence default missing in EF' % (cls, pname))
            ok(init == 'null!', '%s.%s must be null! on insert so the database default applies' % (cls, pname))
    # table-level: primary key
    pk_cols = [c for c, d in cols.items() if 'PRIMARY KEY' in d['rest']] or re.findall(r'PRIMARY KEY \(([^)]*)\)', ' '.join(TABLES[table]['cons']))
    ok(bool(pk_cols), 'table %s has no primary key' % table)

# ---------------------------------------------------------------- 2. seed
seed = strip_sql_comments(rd(P('database', 'seed', '0002_seed_reference_data.sql')))
for m in re.finditer(r'INSERT INTO (\w+)\(([^)]*)\) VALUES\s*(.*?)(ON CONFLICT[^;]*);', seed, re.S):
    table, cols, rows, conflict = m.group(1), [c.strip() for c in m.group(2).split(',')], m.group(3), m.group(4)
    ok(table in TABLES, 'seed targets unknown table ' + table)
    if table not in TABLES:
        continue
    for c in cols:
        ok(c in TABLES[table]['cols'], 'seed column %s.%s does not exist' % (table, c))
    n_rows = 0
    for row in re.finditer(r'^\s*\((.*)\)[,]?\s*$', rows, re.M):
        n_rows += 1
        ok(len(split_top(row.group(1))) == len(cols), 'seed row has wrong column count in %s: %s' % (table, row.group(1)[:50]))
    ok(n_rows > 0, 'no seed rows parsed for ' + table)
    t = re.search(r'ON CONFLICT\s*\((\w+)\)', conflict)
    if t:
        c = TABLES[table]['cols'].get(t.group(1))
        uniq = c is not None and ('PRIMARY KEY' in c['rest'] or 'UNIQUE' in c['rest'] or any(re.match(r'(?i)(CONSTRAINT \w+ )?UNIQUE \(%s\)' % t.group(1), k) for k in TABLES[table]['cons']))
        ok(uniq, 'seed ON CONFLICT target %s.%s is not a PK/unique key' % (table, t.group(1)))
keys = re.findall(r"^\s*\('(\w+)',", seed, re.M)
ok(len(keys) == len(set(keys)), 'duplicate config keys in seed')
cfg_checks = ' '.join(c for c in TABLES['system_configs']['cons'])
for k in ('MaxBooks', 'LoanDays', 'FineRate', 'ReserveHours'):
    ok(k in keys, 'seed lacks business key ' + k)
    ok("'%s'" % k in cfg_checks, 'CHECK constraint does not cover ' + k)
for k in re.findall(r"IN \(([^)]*)\)", cfg_checks):
    for kk in re.findall(r"'(\w+)'", k):
        ok(kk in keys or kk in ('SmtpEnableSsl',), 'CHECK mentions config key %s which is not seeded' % kk)
for k in ('SmtpHost', 'SmtpPort', 'SmtpSenderEmail', 'SmtpEnableSsl', 'SmtpPasswordEncrypted', 'OpenTime', 'CloseTime'):
    ok(k in keys, 'seed lacks Contracts-related key ' + k)
ok(re.search(r"'SmtpPasswordEncrypted'[^\n]*TRUE", seed) is not None, 'SmtpPasswordEncrypted must be is_secret = TRUE')
ok(not re.search(r'password_hash|INSERT INTO users', seed), 'seed must not create users or password hashes')

# ---------------------------------------------------------------- 3. validation + repair
KW = {'SELECT', 'WHERE', 'AND', 'ON', 'GROUP', 'HAVING', 'ORDER', 'LEFT', 'JOIN', 'SET', 'FROM', 'WHEN', 'THEN', 'AS'}
for fname in ('9001_validate_data.sql', '9002_repair_book_counters.sql'):
    text = strip_sql_comments(rd(P('database', 'scripts', fname)))
    ok(not re.search(r'\bFULL\s+JOIN\b', text, re.I), fname + ': FULL JOIN with a non-joinable condition fails in PostgreSQL; use two queries')
    if fname.startswith('9001'):
        ok(not re.search(r'\b(INSERT|UPDATE|DELETE|DROP|TRUNCATE|ALTER)\b', text, re.I), '9001 must be read-only')
    for stmt in [s for s in text.split(';') if s.strip()]:
        aliases = {}
        for m in re.finditer(r'\b(?:FROM|JOIN|UPDATE)\s+(\w+)(?:\s+(?:AS\s+)?(\w+))?', stmt, re.I):
            t, a = m.group(1), m.group(2)
            if t in TABLES:
                aliases[t] = t
                if a and a.upper() not in KW:
                    aliases[a] = t
        for m in re.finditer(r'\b(\w+)\.(\w+)\b', stmt):
            a, col = m.groups()
            if a in aliases and a not in ('s',):
                ok(col in TABLES[aliases[a]]['cols'], '%s: %s.%s does not exist (table %s)' % (fname, a, col, aliases[a]))

# ---------------------------------------------------------------- 4. ERD / CSV / README
erd = rd(P('database', 'erd', 'ERD_PostgreSQL.md'))
erd_ents = set(re.findall(r'^\s+([A-Z_]+) \{', erd, re.M)) | set(re.findall(r'\b([A-Z][A-Z_]+)\s+[|o}{]', erd))
for t in TABLES:
    ok(t.upper() in erd_ents or t.upper() in erd, 'ERD does not mention table ' + t)

# ERD columns (generated from the schema) must match the SQL exactly
m = re.search(r'```mermaid\n(.*?)```', erd, re.S)
ok(m is not None, 'ERD has no mermaid block')
if m:
    for em in re.finditer(r'^\s{4}([A-Z_]+) \{\n(.*?)^\s{4}\}', m.group(1), re.S | re.M):
        tname = em.group(1).lower()
        ok(tname in TABLES, 'ERD entity %s is not a table' % tname)
        if tname in TABLES:
            ecols = [ln.split()[1] for ln in em.group(2).strip().split('\n') if ln.strip()]
            ok(set(ecols) == set(TABLES[tname]['cols']), 'ERD columns of %s differ from SQL: %s' % (tname, sorted(set(ecols) ^ set(TABLES[tname]['cols']))))
csv_path = P('docs', 'database', 'Database_Table_Mapping.csv')
if os.path.exists(csv_path):
    csv_rows = list(csv.DictReader(open(csv_path, encoding='utf-8-sig')))
    csv_tables = {r['LIBERO target table'] for r in csv_rows}
    ok(csv_tables == set(TABLES), 'mapping CSV tables differ from schema: %s' % (csv_tables ^ set(TABLES)))
else:
    print('NOTE: skipping Database_Table_Mapping.csv check (file not present)')
readme = rd(P('README.md'))
for t in TABLES:
    ok(('`%s`' % t) in readme, 'README table list lacks ' + t)

# ---------------------------------------------------------------- 5. misc rules
ok('related_entity' not in SQL + ents + ctx + cfg_src + readme, 'stale related_entity_* reference remains')
example_cfg = P('src', 'LIBERO.Api', 'appsettings.Development.example.json')
if os.path.exists(example_cfg):
    ok('REPLACE_WITH_USER_SECRET' in rd(example_cfg), 'appsettings example must use a placeholder')
    ok('"Default"' in rd(example_cfg), 'appsettings example must use ConnectionStrings:Default (matches src/LIBERO.Api)')
else:
    print('NOTE: skipping appsettings.Development.example.json check (file not present)')
secret_pat = re.compile(r'(?i)(password[ \t]*=[ \t]*(?!REPLACE_WITH|\$\{|<)[^;"\s]{4,}|\bapi[_-]?key\b[ \t]*[:=][ \t]*\S{8,}|BEGIN (RSA )?PRIVATE KEY)')
for root, dirs, files in os.walk(PKG):
    dirs[:] = [d for d in dirs if d not in ('.git', 'bin', 'obj', 'node_modules')]
    for fn in files:
        if fn.endswith(('.sql', '.cs', '.json', '.yml', '.md', '.csv', '.py', '.example')):
            t = rd(os.path.join(root, fn))
            ok(not secret_pat.search(t), 'possible hard-coded secret in %s' % os.path.relpath(os.path.join(root, fn), PKG))

print('static consistency checks executed: %d' % CHECKS)
if ISSUES:
    print('ISSUES (%d):' % len(ISSUES))
    for i in ISSUES:
        print('  - ' + i)
    sys.exit(1)
print('no inconsistency found')

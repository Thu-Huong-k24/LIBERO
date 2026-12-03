#!/usr/bin/env python3
"""
Evidence for the v1.0 audit: runs the ORIGINAL schema (database/archive/0001_init_schema.v1.0.sql), translated to SQLite,
through statements that the requirements say must be accepted or rejected, and prints what v1.0 really did.
(SQLite translation only - not PostgreSQL.)  Usage: python database/tests/v1_defects_demo.py
"""
import os, sqlite3, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sqlite_logic_simulation as S

ARCHIVE = os.path.join(S.ROOT, 'archive', '0001_init_schema.v1.0.sql')


def newdb():
    c = sqlite3.connect(':memory:')
    c.execute('PRAGMA foreign_keys=ON')
    for st in S.split_statements(S.translate(S.read(ARCHIVE))):
        c.execute(st)
    return c


def base(c):
    c.execute("INSERT INTO categories(category_name) VALUES('C')")
    for code in ('R1', 'R2'):
        c.execute("INSERT INTO users(user_code,full_name,email,identity_number,password_hash) VALUES(?,?,?,?,?)", (code, code, code.lower() + '@t.l', 'ID' + code, 'h'))
    c.execute("INSERT INTO books(title,isbn,category_id) VALUES('a','1',1)")
    c.execute("INSERT INTO books(title,isbn,category_id) VALUES('b','2',1)")
    c.execute("INSERT INTO book_copies(book_id,barcode) VALUES(1,'C1')")
    c.execute("INSERT INTO book_copies(book_id,barcode) VALUES(2,'C2')")


def attempt(label, expected, fn):
    c = newdb()
    try:
        fn(c)
        result = 'ACCEPTED'
    except sqlite3.Error as e:
        result = 'REJECTED (%s)' % str(e)[:60]
    verdict = 'DEFECT' if result.split()[0] != expected else 'ok'
    print('%-7s v1.0 %-9s  %s' % (verdict, result.split()[0], label) + ('' if result.startswith('ACCEPTED') else '  -> ' + result[10:-1]))


def loan_mismatch(c):
    base(c)
    c.execute("INSERT INTO reservations(reservation_code,user_id,book_id,book_copy_id,expiration_date,status,confirmed_at) VALUES('RS-1',1,1,1,'2099-01-01 00:00:00','Confirmed','2026-01-01 00:00:00')")
    c.execute("INSERT INTO loans(loan_code,user_id,book_copy_id,reservation_id,due_date) VALUES('TX-1',2,2,1,'2099-01-01 00:00:00')")


def two_otps(c):
    base(c)
    c.execute("INSERT INTO password_reset_otps(user_id,otp_hash,expires_at) VALUES(1,'h','2099-01-01 00:00:00')")
    c.execute("INSERT INTO password_reset_otps(user_id,otp_hash,expires_at) VALUES(1,'h2','2099-01-01 00:00:00')")


def returned_no_cond(c):
    base(c)
    c.execute("INSERT INTO loans(loan_code,user_id,book_copy_id,due_date,status,return_date) VALUES('TX-1',1,1,'2099-01-01 00:00:00','Returned','2026-01-01 00:00:00')")


def paid_no_method(c):
    base(c)
    c.execute("INSERT INTO loans(loan_code,user_id,book_copy_id,due_date) VALUES('TX-1',1,1,'2099-01-01 00:00:00')")
    c.execute("INSERT INTO fines(loan_id,fine_type,amount,reason,status,paid_at) VALUES(1,'Overdue',5000,'r','Paid','2026-01-01 00:00:00')")


print('Original v1.0 schema (translated to SQLite). "DEFECT" = behaviour contradicts the requirement.\n')
attempt('copy condition MinorDamage must be accepted (SDD/Contracts/prototype)', 'ACCEPTED', lambda c: (base(c), c.execute("INSERT INTO book_copies(book_id,barcode,condition_status) VALUES(1,'C9','MinorDamage')")))
attempt('user without identity_number must be accepted (bootstrap Admin, Admin-created)', 'ACCEPTED', lambda c: c.execute("INSERT INTO users(user_code,full_name,email,password_hash) VALUES('A','a','a@t.l','h')"))
attempt('upper-case duplicate of an existing email must be rejected (BR-26)', 'REJECTED', lambda c: (base(c), c.execute("INSERT INTO users(user_code,full_name,email,identity_number,password_hash) VALUES('R3','x','R1@T.L','IDX','h')")))
attempt('reservation holding a copy of a DIFFERENT title must be rejected', 'REJECTED', lambda c: (base(c), c.execute("INSERT INTO reservations(reservation_code,user_id,book_id,book_copy_id,expiration_date) VALUES('RS-1',1,1,2,'2099-01-01 00:00:00')")))
attempt('loan from a reservation of ANOTHER reader/copy must be rejected (BR-13)', 'REJECTED', loan_mismatch)
attempt('two outstanding OTPs for one user must be rejected', 'REJECTED', two_otps)
attempt('Returned loan without a return condition must be rejected (UC-11)', 'REJECTED', returned_no_cond)
attempt('Paid fine without cash payment method must be rejected (BR-16)', 'REJECTED', paid_no_method)
attempt('Damaged copy that is still Available must be rejected (BR-18)', 'REJECTED', lambda c: (base(c), c.execute("INSERT INTO book_copies(book_id,barcode,condition_status,status) VALUES(1,'C9','Damaged','Available')")))

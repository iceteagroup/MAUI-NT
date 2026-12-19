#!/usr/bin/env python3
# MAUI NT: removes the native platforms' branches from the dotnet/maui sources (docs/PATCHES.md, "Native platform code").
# Usage: ppstrip.py SYMBOL,SYMBOL,... file.cs...   (symbols known to be undefined; see docs/PATCHES.md for the list)
# Partially evaluates C# #if/#elif/#else/#endif with a set of symbols known to be undefined; other symbols stay.
import re, sys
FALSE = set(sys.argv[1].split(','))
files = sys.argv[2:]
TOK = re.compile(r'\s*(\|\||&&|==|!=|!|\(|\)|[A-Za-z_][A-Za-z0-9_]*)')
def tokenize(s):
    s = s.split('//')[0].strip(); out=[]; i=0
    while i < len(s):
        m = TOK.match(s, i)
        if not m: raise ValueError(s)
        out.append(m.group(1)); i = m.end()
        while i < len(s) and s[i].isspace(): i+=1
    return out
def parse(toks):
    pos=[0]
    def peek(): return toks[pos[0]] if pos[0]<len(toks) else None
    def nxt(): t=toks[pos[0]]; pos[0]+=1; return t
    def prim():
        t=nxt()
        if t=='!':
            v=prim(); return None if v is None else (not v)
        if t=='(':
            v=orr(); assert nxt()==')'; return v
        if t=='true': return True
        if t=='false': return False
        return False if t in FALSE else None
    def eq():
        a=prim()
        while peek() in ('==','!='):
            op=nxt(); b=prim()
            a = None if a is None or b is None else ((a==b) if op=='==' else (a!=b))
        return a
    def andd():
        a=eq()
        while peek()=='&&':
            nxt(); b=eq()
            a = False if (a is False or b is False) else (True if (a and b) else None)
        return a
    def orr():
        a=andd()
        while peek()=='||':
            nxt(); b=andd()
            a = True if (a is True or b is True) else (False if (a is False and b is False) else None)
        return a
    v=orr(); assert pos[0]==len(toks), toks
    return v
DIR = re.compile(r'^(\s*)#\s*(if|elif|else|endif)\b(.*)$')
changed=0
for f in files:
    src=open(f,encoding='utf-8-sig').read()
    bom = open(f,'rb').read(3)==b'\xef\xbb\xbf'
    lines=src.split('\n'); out=[]
    # stack frames: dict(parent_emit, emitting, emitted_directive, resolved)
    stack=[]
    def cur_emit(): return all(fr['emitting'] for fr in stack)
    for ln in lines:
        m=DIR.match(ln)
        if not m:
            if cur_emit(): out.append(ln)
            continue
        ind,kw,rest=m.groups()
        if kw=='if':
            parent=cur_emit()
            v=parse(tokenize(rest)) if parent else False
            fr={'parent':parent,'emitted':False,'resolved':False,'emitting':False}
            stack.append(fr)
            if not parent: continue
            if v is True: fr['emitting']=True; fr['resolved']=True
            elif v is False: fr['emitting']=False
            else: fr['emitting']=True; fr['emitted']=True; out.append(ln)
        elif kw in ('elif','else'):
            fr=stack[-1]
            if not fr['parent']: continue
            if fr['resolved']: fr['emitting']=False; continue
            v=True if kw=='else' else parse(tokenize(rest))
            if v is False: fr['emitting']=False
            elif v is True:
                fr['emitting']=True; fr['resolved']=True
                if fr['emitted']: out.append(ind+'#else')
            else:
                fr['emitting']=True
                out.append(ln if fr['emitted'] else ind+'#if'+rest)
                fr['emitted']=True
        else:
            fr=stack.pop()
            if fr['parent'] and fr['emitted']: out.append(ln)
    assert not stack, f
    new='\n'.join(out)
    if new!=src:
        changed+=1
        open(f,'w',encoding='utf-8-sig' if bom else 'utf-8',newline='').write(new)
print('changed',changed)

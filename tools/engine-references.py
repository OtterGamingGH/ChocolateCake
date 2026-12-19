"""Summarize Unity member usage from Audit.cs without shipping the decompiled files."""
import collections
import sys
from pathlib import Path

def summarize(source, dest):
    calls=collections.Counter()
    modules=collections.defaultdict(set)
    with source.open(encoding='utf-8-sig') as lines:
        if next(lines).rstrip().split('\t')[-2:]!=['target_assembly','target']:
            raise ValueError('Expected calls.tsv from Audit.cs')
        for line in lines:
            caller,_,_,_,module,method=line.rstrip('\r\n').split('\t',5)
            if not module.startswith('UnityEngine'):continue
            key=module,caller
            calls[key]+=1
            modules[key].add(method)
    with dest.open('w',encoding='utf-8') as f:
        print('Unity assembly','Caller','IL references','Distinct members',sep='\t',file=f)
        for key in sorted(calls):
            print(*key,calls[key],len(modules[key]),sep='\t',file=f)
    print(sum(calls.values()),'member references in',len(set(m for m,c in calls)),'Unity assemblies')

if __name__=='__main__':
    summarize(Path(sys.argv[1]),Path(sys.argv[2]))

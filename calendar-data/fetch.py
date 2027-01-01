"""Fetch annual text tables from Hong Kong Observatory for build-time verification."""
from pathlib import Path
import time
import concurrent.futures
import urllib.request
import re

root=Path(__file__).resolve().parent/'cache'
root.mkdir(exist_ok=True)
def valid(b,y):
    return b.count((str(y)+'年').encode())>=365
def yearly(y):
    name='T%dc.txt'%y
    p=root/name
    if p.exists() and valid(p.read_bytes(),y):return
    for i in range(3):
        try:
            url='https://www.hko.gov.hk/tc/gts/time/calendar/text/files/'+name
            with urllib.request.urlopen(url,timeout=12) as f:b=f.read(90000)
            if not valid(b,y):raise ValueError(f'Unexpected table {y} with {len(b)} bytes')
            p.write_bytes(b)
            time.sleep(.18)
            return
        except Exception:
            if i>=2:raise
            time.sleep(i+1)
if __name__=='__main__':
    yearly(2026)
    print('Retrieved 2026',flush=True)
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        for i,_ in enumerate(pool.map(yearly,range(1901,2101)),1):
            if i%25==0:print(i,'of 200',flush=True)

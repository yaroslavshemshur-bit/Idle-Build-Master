"""Research only: bounded tail summation of the EXISTING rounded Reset Price.

No production changes or input restrictions. Independent decimal prototype;
timings are CPython desktop measurements, not Unity/ARM64 measurements.
"""
from decimal import Decimal, Context, ROUND_HALF_EVEN, ROUND_FLOOR, ROUND_CEILING
from pathlib import Path
import hashlib
import json
import re
import subprocess
import time
from datetime import datetime, timezone

ROOT = Path(__file__).resolve().parents[2]
ASSET = ROOT / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Resources/ResetBalanceTuning.asset'
N = Context(prec=34, rounding=ROUND_HALF_EVEN, Emin=-999999999999, Emax=999999999999)
LO = Context(prec=96, rounding=ROUND_FLOOR, Emin=N.Emin, Emax=N.Emax)
HI = Context(prec=96, rounding=ROUND_CEILING, Emin=N.Emin, Emax=N.Emax)


class Prices:
    def __init__(self, base, ratio):
        self.base, self.ratio = base, ratio
        self.powers = [ratio]
        self.multiplies = 0
        self.price_calls = 0

    def mul(self, a, b):
        self.multiplies += 1
        return N.multiply(a, b)

    def price(self, level):
        self.price_calls += 1
        result, bit = Decimal(1), 0
        while level:
            if bit == len(self.powers):
                self.powers.append(self.mul(self.powers[-1], self.powers[-1]))
            if level & 1:
                result = self.mul(result, self.powers[bit])
            level >>= 1
            bit += 1
        return self.mul(self.base, result).to_integral_value(rounding=ROUND_CEILING)


def probe(prices, level, count, tail=256):
    """For omitted terms use 0 <= prefix <= 8 * omitted * first_tail_price.

    Each 34-digit rounding has relative error <=5e-34. Binary Pow(level)
    propagates <=2*level+1 such factors, so for 0<=level<=Int32.MaxValue
    computed positive raw prices lie between half and twice exact base*r**level.
    Exact raw prices increase (r>1); ceil changes a price by less than one.
    Therefore every earlier rounded/ceiled price is <=8*first_tail_price.
    This bound does NOT assume rounded Pow is monotone or geometric.
    Directed sums enclose the true sum. Equal rounded endpoints certify it.
    A non-certified result is research evidence, never a purchasable quote.
    """
    if count == 0:
        return Decimal(0), Decimal(0)
    omitted = max(0, count-tail)
    low = high = Decimal(0)
    first = None
    for i in range(level+omitted, level+count):
        value = prices.price(i)
        if first is None:
            first = value
        low = LO.add(low, value)
        high = HI.add(high, value)
    if omitted:
        high = HI.add(high, HI.multiply(first, Decimal(8*omitted)))
    return N.plus(low), N.plus(high)


def main():
    asset_bytes = ASSET.read_bytes()
    params = {key: Decimal(c).scaleb(int(e)) for key, c, e in re.findall(
        r'- id: (reset\.[^\r\n]+)\s+kind: \d+\s+coefficient: ([^\s]+)\s+exponent: (-?\d+)',
        asset_bytes.decode('utf-8'))}
    rows = []
    for key, base in params.items():
        if not key.startswith('reset.price.'):
            continue
        name = key[len('reset.price.'):]
        ratio, cap = params['reset.ratio.'+name], int(params['reset.cap.'+name])
        cases = {(0, min(cap, n)) for n in (1, 5, 10, 100, 1000, 1000000, cap)}
        cases |= {(cap-min(cap,n), min(cap,n)) for n in (1, 10, 1000)}
        for level, count in sorted(cases):
            prices = Prices(base, ratio)
            start = time.perf_counter()
            low, high = probe(prices, level, count)
            elapsed = (time.perf_counter()-start)*1000
            direct = None
            if count <= 1000:
                # Exact integer sum for moderate magnitudes only. Large exponent
                # vectors use interval certification, not giant materialization.
                values = Prices(base, ratio)
                if values.price(level+count-1).adjusted() < 4096:
                    direct = N.plus(Decimal(sum(int(values.price(i)) for i in range(level,level+count))))
                    assert low <= direct <= high
                    if low == high:
                        assert low == direct
            rows.append(dict(id=name,base=str(base),ratio=str(ratio),cap=cap,level=level,count=count,
                certified=low==high,lower=str(low),upper=str(high),direct=str(direct) if direct is not None else None,
                milliseconds=elapsed,priceCalls=prices.price_calls,multiplies=prices.multiplies))
    out = dict(utc=datetime.now(timezone.utc).isoformat(),
        commit=subprocess.check_output(['git','rev-parse','HEAD'],cwd=ROOT,text=True).strip(),
        scriptSha256=hashlib.sha256(Path(__file__).read_bytes()).hexdigest(),
        assetSha256=hashlib.sha256(asset_bytes).hexdigest(),
        runtime='CPython desktop; NOT Unity/ARM64',precision=34,intervalPrecision=96,tail=256,
        cases=len(rows),certified=sum(r['certified'] for r in rows),
        exactIntegerCrossChecks=sum(r['direct'] is not None for r in rows),
        maxMilliseconds=max(r['milliseconds'] for r in rows),results=rows)
    target=ROOT/'Docs/UI/Verification/R10.3-ResetAlgorithmProbe.json'
    target.write_text(json.dumps(out,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({k:v for k,v in out.items() if k!='results'},indent=2))
    print('Unresolved:',[(r['id'],r['level'],r['count']) for r in rows if not r['certified']])


if __name__ == '__main__':
    main()

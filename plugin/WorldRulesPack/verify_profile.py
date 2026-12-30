"""Read-only check of Valheim 42 world metadata against the deployed profile."""
import io
import json
import struct
import sys
from pathlib import Path


def read_keys(data):
    stream = io.BytesIO(data)

    def number(fmt):
        return struct.unpack("<" + fmt, stream.read(struct.calcsize("<" + fmt)))[0]

    def string():
        length = 0
        for shift in range(0, 35, 7):
            byte = number("B")
            length |= (byte & 127) << shift
            if byte < 128:
                raw = stream.read(length)
                if len(raw) != length:
                    raise ValueError("Truncated FWL string")
                return raw.decode("utf-8")
        raise ValueError("Invalid FWL string length")

    if number("i") != len(data) - 4 or number("i") != 42:
        raise ValueError("Expected a complete FWL2 v42 file")
    string()  # name
    string()  # seed name
    number("i")
    number("q")
    number("i")
    number("?")
    count = number("i")
    if not 0 <= count <= len(data):
        raise ValueError("Invalid key count")
    return [string() for _ in range(count)]


def check(keys, rates):
    actual = {}
    for raw in keys:
        key, _, value = raw.lower().partition(" ")
        if key == "preset":
            raise ValueError("Preset may override explicit settings on load")
        if key in rates:
            if key in actual:
                raise ValueError("Duplicate key: " + key)
            actual[key] = float(value)
    for key, target in rates.items():
        # Missing rate keys use the native 100 percent multiplier.
        value = actual.get(key, 100)
        if value != target:
            raise ValueError(f"{key}: expected {target}, found {value}")


if __name__ == "__main__":
    profile = json.loads(Path(__file__).with_name("profile.json").read_text(encoding="utf-8"))
    check(read_keys(Path(sys.argv[1]).read_bytes()), profile["ratesPercent"])
    print("FWL2 OK", profile["ratesPercent"])

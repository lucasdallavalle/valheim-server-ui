package main

import (
	"math"
	"os"
	"strconv"
	"strings"
)

type ticks struct{ total, steal uint64 }

const nilValue = -1

func readTicks(line string) (ticks, bool) {
	f := strings.Fields(line)
	if len(f) < 9 || f[0] != "cpu" {
		return ticks{}, false
	}
	var t ticks
	for i := 1; i <= 8; i++ {
		n, e := strconv.ParseUint(f[i], 10, 64)
		if e != nil {
			return ticks{}, false
		}
		t.total += n
		if i == 8 {
			t.steal = n
		}
	}
	return t, true
}
func stealPct(a, b ticks) float64 {
	if a.total == 0 || b.total <= a.total || b.steal < a.steal || b.steal-a.steal > b.total-a.total {
		return nilValue
	}
	return math.Round(float64(b.steal-a.steal)*1000/float64(b.total-a.total)) / 10
}

var lastCPU ticks

func sampleCPU() *float64 {
	data, err := os.ReadFile("/proc/stat")
	if err != nil {
		return nil
	}
	t, ok := readTicks(strings.SplitN(string(data), "\n", 2)[0])
	if !ok {
		return nil
	}
	v := stealPct(lastCPU, t)
	lastCPU = t
	if v < 0 {
		return nil
	}
	return &v
}
func appendPoint(h []Point, p Point) []Point {
	for len(h) > 0 && h[0].At <= p.At-86400 {
		h = h[1:]
	}
	if len(h) > 0 {
		a := &h[len(h)-1]
		if p.At/10 == a.At/10 && p.Revision == a.Revision && p.Players == a.Players {
			a.At = p.At
			a.Delivery.add(p.Delivery)
			a.Peak = max(a.Peak, p.Peak)
			a.Blocked += p.Blocked
			a.Queue = max(a.Queue, p.Queue)
			a.Backlog = max(a.Backlog, p.Backlog)
			a.Gap = max(a.Gap, p.Gap)
			if p.CPU != nil && (a.CPU == nil || *p.CPU > *a.CPU) {
				a.CPU = p.CPU
			}
			if p.Wait != nil && (a.Wait == nil || *p.Wait > *a.Wait) {
				a.Wait = p.Wait
			}
			if p.Ping != nil && (a.Ping == nil || *p.Ping > *a.Ping) {
				a.Ping = p.Ping
			}
			a.Hits += p.Hits
			a.Changes += p.Changes
			a.Delay = max(a.Delay, p.Delay)
			a.Save = max(a.Save, p.Save)
			if p.ZoneMS > a.ZoneMS {
				a.ZoneMS = p.ZoneMS
				a.Zone = p.Zone
			}
			if p.ModPeak > a.ModPeak {
				a.ModPeak = p.ModPeak
				a.Mod = p.Mod
			}
			return h
		}
	}
	return append(h, p)
}

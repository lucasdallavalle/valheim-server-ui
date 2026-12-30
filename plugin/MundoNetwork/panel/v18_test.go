package main

import "testing"

func TestDelivery(t *testing.T) {
	h := appendPoint([]Point{{At: 60, Delivery: Delivery{2, 1, 3, 500}}}, Point{At: 62, Delivery: Delivery{3, 4, 5, 100}})
	if len(h) != 1 || h[0].Delivery != (Delivery{5, 5, 8, 500}) {
		t.Fatal(h)
	}
}
func TestV18(t *testing.T) {
	a, ok := readTicks("cpu  10 0 0 80 0 0 0 10 9 0")
	b, _ := readTicks("cpu  20 0 0 150 0 0 0 30 15 0")
	if !ok || stealPct(a, b) != 20 || stealPct(a, a) != nilValue {
		t.Fatal("cpu steal")
	}
	if _, ok := readTicks("cpu 1 xyz"); ok {
		t.Fatal("bad sample")
	}
	h := []Point{{At: 1}, {At: 60, Peak: 2, Players: 1, Revision: 2}, {At: 64, Peak: 4, Players: 1, Revision: 2}}
	h = appendPoint(h, Point{At: 65, Peak: 3, Players: 1, Revision: 2, Blocked: 3})
	if len(h) != 3 || h[2].Peak != 4 || h[2].Blocked != 3 {
		t.Fatal(h)
	}
	h = appendPoint(h, Point{At: 86500})
	if len(h) != 1 {
		t.Fatal("expiration", h)
	}
}

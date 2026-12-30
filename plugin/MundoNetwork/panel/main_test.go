package main

import (
	"fmt"
	"io"
	"net/http"
	"net/http/httptest"
	"strings"
	"testing"
)

func TestDashboard(t *testing.T) {
	old, dir := manager, root
	defer func() { manager, root = old, dir }()
	root = t.TempDir()
	if err := save("settings", Settings{Revision: 1}); err != nil {
		t.Fatal(err)
	}
	backend := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if r.URL.Path == "/" {
			if r.Header.Get("Cookie") != "" {
				t.Error("private shell")
			}
			fmt.Fprint(w, "<head></head>")
			return
		}
		if r.URL.Path != "/api/v1/auth/me" {
			t.Error("bad auth path")
		}
		c, _ := r.Cookie("session")
		fmt.Fprintf(w, `{"user":{"id":1,"role":%q}}`, c.Value)
	}))
	defer backend.Close()
	manager = backend.URL
	h := routes()
	check := func(role, origin, method, path, body string, want int) string {
		r := httptest.NewRequest(method, "https://test"+path, strings.NewReader(body))
		if role != "" {
			r.AddCookie(&http.Cookie{Name: "session", Value: role})
		}
		r.Header.Set("Origin", origin)
		r.Header.Set("Content-Type", "application/json")
		r.Header.Set("X-Requested-With", "valheim-ui")
		w := httptest.NewRecorder()
		h.ServeHTTP(w, r)
		if w.Code != want {
			t.Fatalf("got %d expected %d", w.Code, want)
		}
		b, _ := io.ReadAll(w.Result().Body)
		return string(b)
	}
	path := "/mundo-network/state"
	ok := "https://test"
	body := `{"revision":1,"observe":true,"owners":true,"creatureQueue":true,"congestion":true,"aging":true,"pace":true,"priority":true,"adaptive":true,"cleanup":true,"cadence":true}`
	check("", "", "GET", path, "", 401)
	check("viewer", ok, "PUT", path, body, 403)
	check("operator", ok, "PUT", path, body, 403)
	check("admin", "https://evil", "PUT", path, body, 403)
	check("admin", ok, "PUT", path, `{"revision":1,"cleanup":true}`, 400)
	check("admin", ok, "PUT", path, `{"revision":1,"observe":true,"preGenerate":true,"zoneX":151}`, 400)
	check("admin", ok, "PUT", path, `{"revision":1,"balance":true}`, 400)
	check("admin", ok, "PUT", path, `{"revision":1,"owners":true}`, 400)
	check("admin", ok, "PUT", path, `{"revision":1,"observe":true,"ashBatch":true}`, 400)
	check("admin", ok, "PUT", path, body, 200)
	if !strings.Contains(check("viewer", ok, "GET", path, "", 200), `"creatureQueue":true`) {
		t.Fatal("scheduler")
	}

	check("admin", ok, "PUT", path, body, 409)
	if !strings.Contains(check("viewer", ok, "GET", path, "", 200), `"revision":2`) {
		t.Fatal("not saved")
	}
	check("admin", ok, "PUT", path, `{"revision":2}`, 200)
	if !strings.Contains(check("admin", ok, "GET", "/", "", 200), "/mundo-network/panel.js") {
		t.Fatal("missing script")
	}
	check("", ok, "GET", "/api/v1/events", "", 404)
}

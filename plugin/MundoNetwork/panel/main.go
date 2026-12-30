// A narrow same-origin extension. The manager remains authoritative for sessions.
package main

import (
	"bytes"
	"crypto/sha256"
	_ "embed"
	"encoding/json"
	"io"
	"log"
	"net/http"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"time"
)

//go:embed panel.js
var script []byte
var manager = "http://127.0.0.1:8080"
var root = "/var/lib/valheim/instances/lab-vanilla/network"
var client = &http.Client{Timeout: 3 * time.Second, CheckRedirect: func(*http.Request, []*http.Request) error { return http.ErrUseLastResponse }}
var lock sync.Mutex

type Settings struct {
	CreatureQueue bool `json:"creatureQueue"`
	Aging         bool `json:"aging"`
	Owners        bool `json:"owners"`
	Congestion    bool `json:"congestion"`
	AshBatch      bool `json:"ashBatch"`
	SmartSave     bool `json:"smartSave"`
	Profile       bool `json:"profile"`
	Balance       bool `json:"balance"`
	PreGenerate   bool `json:"preGenerate"`
	ZoneX         int  `json:"zoneX"`
	ZoneY         int  `json:"zoneY"`
	Request       int  `json:"request"`
	Revision      int  `json:"revision"`
	Observe       bool `json:"observe"`
	Cadence       bool `json:"cadence"`
	Pace          bool `json:"pace"`
	Adaptive      bool `json:"adaptive"`
	Priority      bool `json:"priority"`
	Cleanup       bool `json:"cleanup"`
}
type Link struct {
	Ping  *int     `json:"ping"`
	Delay *float64 `json:"delay"`
}
type Delivery struct {
	Moved   int     `json:"moved,omitempty"`
	Aged    int     `json:"aged,omitempty"`
	Limited int     `json:"limited,omitempty"`
	WaitMs  float64 `json:"waitMs,omitempty"`
}

func (d *Delivery) add(r Delivery) {
	d.Moved += r.Moved
	d.Aged += r.Aged
	d.Limited += r.Limited
	d.WaitMs = max(d.WaitMs, r.WaitMs)
}

type Point struct {
	Delivery
	CPU      *float64 `json:"cpu,omitempty"`
	Hits     int      `json:"hits,omitempty"`
	Changes  int      `json:"changes,omitempty"`
	Delay    float64  `json:"delay,omitempty"`
	Save     float64  `json:"save,omitempty"`
	Zone     string   `json:"zone,omitempty"`
	ZoneMS   float64  `json:"zoneMs,omitempty"`
	Mod      string   `json:"mod,omitempty"`
	ModPeak  float64  `json:"modPeak,omitempty"`
	Ping     *int     `json:"ping,omitempty"`
	Wait     *float64 `json:"wait,omitempty"`
	Gap      float64  `json:"gap,omitempty"`
	Backlog  int      `json:"backlog,omitempty"`
	Revision int      `json:"revision,omitempty"`
	At       int64    `json:"at"`
	Peak     float64  `json:"peak"`
	Queue    int      `json:"queue"`
	Blocked  int      `json:"blocked"`
	Players  int      `json:"players"`
}

var history []Point

func file(s string) string { return filepath.Join(root, s+".json") }
func load(s string, v any) error {
	b, e := os.ReadFile(file(s))
	if e != nil {
		return e
	}
	return json.Unmarshal(b, v)
}
func save(s string, v any) error {
	b, e := json.Marshal(v)
	if e != nil {
		return e
	}
	f, e := os.CreateTemp(root, ".state-")
	if e != nil {
		return e
	}
	defer os.Remove(f.Name())
	if _, e = f.Write(b); e == nil {
		e = f.Sync()
	}
	closeErr := f.Close()
	if e != nil {
		return e
	}
	if closeErr != nil {
		return closeErr
	}
	return os.Rename(f.Name(), file(s))
}
func collect() {
	var last, checkpoint int64
	if len(history) > 0 {
		last = history[len(history)-1].At
	}
	for range time.Tick(2 * time.Second) {
		var row struct {
			V18 struct {
				Seen, Changes                 int
				HpMs, SaveMs, ZoneMs, ModPeak float64
				Zone, Mods                    string
			}
			At       int64
			Peak     float64
			Active   bool
			Settings Settings
			Rows     []struct {
				Delivery                           Delivery
				Queue, QueuePeak, Blocked, Backlog int
				Gap                                float64
				Steam                              *Link
			}
		}
		if load("live", &row) != nil || !row.Active || row.At <= last || time.Now().Unix()-row.At > 10 {
			continue
		}
		last = row.At
		v := row.V18
		p := Point{CPU: sampleCPU(), Hits: v.Seen, Changes: v.Changes, Delay: v.HpMs, Save: v.SaveMs, Zone: v.Zone, ZoneMS: v.ZoneMs, Mod: v.Mods, ModPeak: v.ModPeak, At: row.At, Peak: row.Peak, Players: len(row.Rows), Revision: row.Settings.Revision}
		for _, r := range row.Rows {
			p.Queue = max(p.Queue, r.Queue, r.QueuePeak)
			p.Blocked += r.Blocked
			p.Delivery.add(r.Delivery)
			p.Gap = max(p.Gap, r.Gap)
			p.Backlog = max(p.Backlog, r.Backlog)
			if s := r.Steam; s != nil {
				if s.Ping != nil && (p.Ping == nil || *s.Ping > *p.Ping) {
					p.Ping = s.Ping
				}
				if s.Delay != nil && (p.Wait == nil || *s.Delay > *p.Wait) {
					p.Wait = s.Delay
				}
			}
		}
		lock.Lock()
		history = appendPoint(history, p)
		if last-checkpoint >= 120 {
			checkpoint = last
			if e := save("history", history); e != nil {
				log.Print(e)
			}
		}
		lock.Unlock()
	}
}
func auth(r *http.Request) (string, int64) {
	if r.Header.Get("Cookie") == "" {
		return "", 0
	}
	req, _ := http.NewRequestWithContext(r.Context(), "GET", manager+"/api/v1/auth/me", nil)
	req.Header.Set("Cookie", r.Header.Get("Cookie"))
	req.Header.Set("X-Requested-With", "valheim-ui")
	resp, e := client.Do(req)
	if e != nil {
		return "", 0
	}
	defer resp.Body.Close()
	var a struct {
		User struct {
			Role     string
			ID       int64
			Disabled bool
		}
	}
	if resp.StatusCode != 200 || json.NewDecoder(io.LimitReader(resp.Body, 65536)).Decode(&a) != nil || a.User.Disabled || a.User.ID <= 0 {
		return "", 0
	}
	switch a.User.Role {
	case "admin", "operator", "viewer":
		return a.User.Role, a.User.ID
	}
	return "", 0
}
func state(w http.ResponseWriter, r *http.Request) {
	w.Header().Set("Cache-Control", "private, no-store")
	w.Header().Set("X-Content-Type-Options", "nosniff")
	role, id := auth(r)
	if role == "" {
		w.WriteHeader(401)
		return
	}
	lock.Lock()
	defer lock.Unlock()
	var saved Settings
	if load("settings", &saved) != nil {
		http.Error(w, "settings", 503)
		return
	}
	switch r.Method {
	case "PUT":
		if role != "admin" || r.Header.Get("Origin") != "https://"+r.Host || r.Header.Get("X-Requested-With") != "valheim-ui" || r.Header.Get("Content-Type") != "application/json" {
			w.WriteHeader(403)
			return
		}
		var desired Settings
		dec := json.NewDecoder(http.MaxBytesReader(w, r.Body, 1024))
		dec.DisallowUnknownFields()
		if dec.Decode(&desired) != nil || dec.Decode(new(any)) != io.EOF || (desired.AshBatch && !desired.PreGenerate) || (!desired.Observe && (desired.CreatureQueue || desired.Aging || desired.Owners || desired.Congestion || desired.Pace || desired.Adaptive || desired.Cleanup || desired.Priority || desired.Cadence || desired.SmartSave || desired.Profile || desired.Balance || desired.PreGenerate)) {
			w.WriteHeader(400)
			return
		}
		if saved.Revision != desired.Revision {
			w.WriteHeader(409)
			return
		}
		// Explicit, one-shot request only. Regular saves cannot trigger generation.
		desired.Request = saved.Request
		if desired.PreGenerate {
			if desired.ZoneX < -150 || desired.ZoneX > 150 || desired.ZoneY < -150 || desired.ZoneY > 150 || desired.ZoneX*desired.ZoneX+desired.ZoneY*desired.ZoneY > 22500 {
				w.WriteHeader(400)
				return
			}
			desired.Request = desired.Revision + 1
		}
		desired.Revision++
		if save("settings", desired) != nil {
			http.Error(w, "write", 500)
			return
		}
		log.Printf("admin=%d settings=%+v", id, desired)
		saved = desired
	case "GET":
	default:
		w.WriteHeader(405)
		return
	}
	var live json.RawMessage
	if load("live", &live) != nil {
		live = nil
	}
	start := 0
	if r.URL.Query().Get("history") != "1" {
		start = max(0, len(history)-2)
	}
	for start < len(history) && history[start].At <= time.Now().Unix()-86400 {
		start++
	}
	w.Header().Set("Content-Type", "application/json")
	json.NewEncoder(w).Encode(map[string]any{"admin": role == "admin", "saved": saved, "live": live, "history": history[start:], "now": time.Now().Unix()})
}
func html(w http.ResponseWriter, r *http.Request) {
	// Only serve the manager's public SPA shell, never proxy an authenticated request.
	if r.Method != "GET" || strings.HasPrefix(r.URL.Path, "/api/") {
		w.WriteHeader(404)
		return
	}
	resp, e := client.Get(manager + "/")
	if e != nil {
		w.WriteHeader(502)
		return
	}
	defer resp.Body.Close()
	body, e := io.ReadAll(io.LimitReader(resp.Body, 1<<20))
	if e != nil || resp.StatusCode != 200 || !bytes.Contains(body, []byte("</head>")) {
		w.WriteHeader(502)
		return
	}
	for _, k := range []string{"Content-Security-Policy", "X-Frame-Options", "X-Content-Type-Options", "Referrer-Policy", "Permissions-Policy", "Content-Type"} {
		if v := resp.Header.Get(k); v != "" {
			w.Header().Set(k, v)
		}
	}
	w.Header().Set("Cache-Control", "no-store")
	w.Write(bytes.Replace(body, []byte("</head>"), []byte("<script defer src=\"/mundo-network/panel.js\"></script></head>"), 1))
}
func routes() http.Handler {
	mux := http.NewServeMux()
	mux.HandleFunc("/mundo-network/state", state)
	mux.HandleFunc("GET /mundo-network/panel.js", func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("Content-Type", "text/javascript; charset=utf-8")
		w.Header().Set("Cache-Control", "no-cache")
		w.Header().Set("X-Content-Type-Options", "nosniff")
		w.Write(script)
	})
	mux.HandleFunc("/", html)
	return mux
}
func main() {
	_ = load("history", &history)
	go collect()
	log.Printf("panel=%x", sha256.Sum256(script))
	s := &http.Server{Addr: "127.0.0.1:18086", Handler: routes(), ReadHeaderTimeout: 4 * time.Second, ReadTimeout: 6 * time.Second, WriteTimeout: 8 * time.Second, IdleTimeout: 30 * time.Second}
	log.Fatal(s.ListenAndServe())
}

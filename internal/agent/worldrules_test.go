package agent

import (
	"context"
	"net/http"
	"net/http/httptest"
	"net/url"
	"testing"
)

func TestWorldRulesHTTP(t *testing.T) {
	p := testPaths(t)
	s := &Service{}
	q := url.Values{"world": {"Dedicated"}, "combat": {""}}
	ctx := context.Background()
	if ok, err := s.ApplyWorldRules(ctx, p, 2456, q); ok || err != nil {
		t.Fatal(ok, err)
	}
	installPlugin(t, p, "1.21.3")
	cfg, err := EnsureConfig(p, 2456)
	if err != nil {
		t.Fatal(err)
	}
	for _, status := range []int{200, 404, 500} {
		srv := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
			if r.Header.Get("Authorization") != "Bearer "+cfg.Token || r.Method != "POST" || r.URL.Path != "/v1/commands/worldrules" || r.URL.RawQuery != q.Encode() {
				t.Error("invalid worldrules request")
			}
			w.WriteHeader(status)
			_, _ = w.Write([]byte(`{"ok":true}`))
		}))
		s.baseURL = func(int) string { return srv.URL }
		s.http = srv.Client()
		ok, err := s.ApplyWorldRules(ctx, p, 2456, q)
		srv.Close()
		if ok != (status == 200) || (err == nil) != ok {
			t.Fatal(status, ok, err)
		}
	}
}

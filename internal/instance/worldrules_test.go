package instance

import (
	"context"
	"errors"
	"net/url"
	"os"
	"strings"
	"testing"

	"github.com/jonasthim/valheim-server-ui/internal/domain"
	"github.com/jonasthim/valheim-server-ui/internal/supervisor"
)

func TestWorldRuleChanges(t *testing.T) {
	c := validConfig(2456)
	c.Preset = "hard"
	c.Modifiers.Combat = "easy"
	c.SetKeys = []string{"nomap"}
	n := c
	n.Modifiers.Combat = ""
	n.SetKeys = nil
	q := worldRuleChanges(c, n)
	if q.Encode() != "combat=&nomap=false&preset=hard&reset=false&world=Dedicated" {
		t.Fatal(q)
	}
	n.Preset = ""
	q = worldRuleChanges(c, n)
	if q.Get("reset") != "true" || !q.Has("preset") || !q.Has("portals") || !q.Has("fire") {
		t.Fatal(q)
	}
}

func TestWorldRulesRunning(t *testing.T) {
	svc, sup, _ := newTestService(t)
	ctx := context.Background()
	c := validConfig(2456)
	c.BepInExEnabled = true
	if _, err := svc.Create(ctx, "main", "Main", c, false); err != nil {
		t.Fatal(err)
	}
	sup.setStatus("main", supervisor.Status{State: supervisor.StateRunning, PID: 1})
	calls := 0
	var failure error
	svc.RegisterWorldRulesApplier(func(_ context.Context, p domain.InstancePaths, port int, q url.Values) (bool, error) {
		calls++
		if p.Root != svc.Paths("main").Root || port != 2456 || q.Get("world") != "Dedicated" {
			t.Fatal(q)
		}
		return failure == nil, failure
	})
	c.Modifiers.Resources = "more"
	in, err := svc.Update(ctx, "main", nil, &c, nil)
	if err != nil || in.PendingRestart || calls != 1 {
		t.Fatalf("live: %v %v %d", in, err, calls)
	}
	p := svc.Paths("main")
	launch, err := os.ReadFile(p.LaunchFile())
	if err != nil || strings.Contains(string(launch), "-modifier") {
		t.Fatalf("launch %v", err)
	}
	marker, err := os.ReadFile(rulesFile(p))
	if err != nil || string(marker) != savedWorldRules(c) {
		t.Fatalf("marker %s %v", marker, err)
	}
	failure = errors.New("rejected")
	n := c
	n.Modifiers.Resources = "less"
	if _, err = svc.Update(ctx, "main", nil, &n, nil); !errors.Is(err, failure) {
		t.Fatal(err)
	}
	current, err := svc.Get(ctx, "main")
	if err != nil || current.Config.Modifiers.Resources != "more" {
		t.Fatal("rejected config persisted")
	}
	failure = nil
	n.Name = "Another Name"
	in, err = svc.Update(ctx, "main", nil, &n, nil)
	if err != nil || !in.PendingRestart || calls != 3 {
		t.Fatalf("mixed: %v %v %d", in, err, calls)
	}
	n.World = "NewWorld"
	n.Modifiers.Resources = "most"
	in, err = svc.Update(ctx, "main", nil, &n, nil)
	if err != nil || !in.PendingRestart || calls != 3 || fileExists(rulesFile(p)) {
		t.Fatalf("other world: %v %v %d", in, err, calls)
	}
}

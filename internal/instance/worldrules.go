package instance

import (
	"context"
	"encoding/json"
	"errors"
	"net/url"
	"os"
	"path/filepath"
	"slices"
	"strconv"

	"github.com/jonasthim/valheim-server-ui/internal/domain"
)

type WorldRulesApplier func(context.Context, domain.InstancePaths, int, url.Values) (bool, error)

func (s *Service) RegisterWorldRulesApplier(fn WorldRulesApplier) { s.applyWorldRules = fn }

func worldRuleChanges(a, b domain.InstanceConfig) url.Values {
	q := url.Values{}
	reset := a.Preset != b.Preset
	if reset || a.Modifiers != b.Modifiers {
		q.Set("preset", b.Preset)
		q.Set("reset", strconv.FormatBool(reset))
		for _, k := range domain.ModifierOrder {
			if reset || a.Modifiers.Value(k) != b.Modifiers.Value(k) {
				q.Set(k, b.Modifiers.Value(k))
			}
		}
	}
	for _, k := range domain.SetKeys {
		enabled := slices.Contains(b.SetKeys, k)
		if reset || enabled != slices.Contains(a.SetKeys, k) {
			q.Set(k, strconv.FormatBool(enabled))
		}
	}
	if len(q) > 0 {
		q.Set("world", b.World)
	}
	return q
}

func savedWorldRules(c domain.InstanceConfig) string {
	keys := append([]string(nil), c.SetKeys...)
	slices.Sort(keys)
	data, _ := json.Marshal(struct {
		World, Preset string
		Modifiers     domain.Modifiers
		SetKeys       []string
	}{c.World, c.Preset, c.Modifiers, keys})
	return string(data)
}

func rulesFile(p domain.InstancePaths) string {
	return filepath.Join(p.Root, "world-rules-in-save.json")
}

func recordLiveRules(p domain.InstancePaths, c domain.InstanceConfig) error {
	path := rulesFile(p)
	if err := os.WriteFile(path+".tmp", []byte(savedWorldRules(c)), 0600); err != nil {
		return err
	}
	if err := os.Rename(path+".tmp", path); err != nil {
		_ = os.Remove(path + ".tmp")
		return err
	}
	return nil
}
func clearLiveRules(p domain.InstancePaths) error {
	err := os.Remove(rulesFile(p))
	if errors.Is(err, os.ErrNotExist) {
		return nil
	}
	return err
}

package agent

import (
	"github.com/jonasthim/valheim-server-ui/internal/domain"
	"os"
	"testing"
	"time"
)

func TestPerformanceHistory(t *testing.T) {
	h := perfHistory{}
	h.append(domain.PerfSample{Game: &domain.GamePerf{Mods: []string{"a"}}}, readCPU("cpu 0 0 0 0 0 0 0 0 0\ncpu0 0 0 0 0 0 0 0 0"))
	old := h.samples[0]
	h.append(domain.PerfSample{}, readCPU("cpu 20 0 5 60 5 0 0 10 20\ncpu0 20 0 5 60 5 0 0 10 20"))
	p := h.samples[1]
	if h.samples[0].CPU != nil || *p.CPU != 25 || *p.Steal != 10 || p.Cores[0] != 25 || len(h.samples[0].Game.Mods) != 0 || len(old.Game.Mods) != 1 {
		t.Fatal(h)
	}
	for i := range 500 {
		h.append(domain.PerfSample{Online: i}, nil)
	}
	if len(h.samples) != 360 || h.samples[0].Online != 140 {
		t.Fatal("unbounded history")
	}
}
func TestPerformanceSaves(t *testing.T) {
	path := t.TempDir() + "/console.log"
	if err := os.WriteFile(path, []byte("12/23/2026 16:19:25: PrepareSave: ZDOExtraData.PrepareSave done [1,437ms]\n12/23/2026 16:19:28: World save (5/5) done. Total time [2,514ms]\n12/23/2026 16:49:28: World save (5/5) done. Total time [315ms]\n"), 0600); err != nil {
		t.Fatal(err)
	}
	s := recentSaves(path)
	if len(s) != 2 || s[0].Duration != 2514 || *s[0].Prepare != 1437 || s[1].Prepare != nil {
		t.Fatal(s)
	}
}
func TestPerformanceSampling(t *testing.T) {
	s := NewService(nil, nil, nil, nil)
	st := &domain.AgentStatus{Ready: true}
	for range 3 {
		s.samplePerformance("test", st, &domain.GamePerf{Sampled: time.Unix(1, 0)})
	}
	if len(s.states["test"].metrics.samples) != 1 {
		t.Fatal("duplicated interval")
	}
}

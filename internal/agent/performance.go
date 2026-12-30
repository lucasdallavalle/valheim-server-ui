package agent

import (
	"context"
	"encoding/json"
	"io"
	"os"
	"regexp"
	"strconv"
	"strings"
	"time"

	"github.com/jonasthim/valheim-server-ui/internal/domain"
)

type cpuTimes struct{ total, busy, steal uint64 }
type perfHistory struct {
	cpu     []cpuTimes
	samples []domain.PerfSample
	world   int64
}

func readCPU(text string) []cpuTimes {
	var result []cpuTimes
	for _, line := range strings.Split(text, "\n") {
		if !strings.HasPrefix(line, "cpu") {
			break
		}
		fields := strings.Fields(line)
		if len(fields) < 9 {
			return nil
		}
		var c cpuTimes
		// Guest counters are already included in user/nice.
		for i, v := range fields[1:9] {
			n, err := strconv.ParseUint(v, 10, 64)
			if err != nil {
				return nil
			}
			c.total += n
			if i < 3 || i == 5 || i == 6 {
				c.busy += n
			}
			if i == 7 {
				c.steal = n
			}
		}
		result = append(result, c)
	}
	return result
}

func (h *perfHistory) append(point domain.PerfSample, current []cpuTimes) {
	if len(current) == len(h.cpu) {
		for i, c := range current {
			prev := h.cpu[i]
			if c.total <= prev.total || c.busy < prev.busy || c.steal < prev.steal {
				point.Cores = nil
				break
			}
			dt := float64(c.total - prev.total)
			usage, steal := 100*float64(c.busy-prev.busy)/dt, 100*float64(c.steal-prev.steal)/dt
			if usage+steal > 100.01 {
				point.Cores = nil
				break
			}
			if i == 0 {
				point.CPU = &usage
				point.Steal = &steal
			} else {
				point.Cores = append(point.Cores, usage)
			}
		}
	}
	h.cpu = current
	if n := len(h.samples); n > 0 {
		if old := h.samples[n-1].Game; old != nil {
			compact := *old
			compact.Players = []domain.PerfPlayer{}
			compact.Mods = []string{}
			h.samples[n-1].Game = &compact
		}
		if n >= 360 {
			h.samples = h.samples[1:]
		}
	}
	h.samples = append(h.samples, point)
}

func (s *Service) samplePerformance(id string, st *domain.AgentStatus, game *domain.GamePerf) {
	if !st.Ready {
		return
	}
	now := s.now().UTC()
	s.mu.Lock()
	x := s.states[id]
	if x == nil {
		x = &state{}
		s.states[id] = x
	}
	h := &x.metrics
	if h.world != st.World.WorldUID || (x.status != nil && st.UptimeSeconds < x.status.UptimeSeconds) {
		*h = perfHistory{world: st.World.WorldUID}
	}
	if n := len(h.samples); n > 0 {
		last := h.samples[n-1]
		if game == nil && now.Sub(last.At) < 5*time.Second || game != nil && last.Game != nil && game.Sampled.Equal(last.Game.Sampled) {
			s.mu.Unlock()
			return
		}
	}
	s.mu.Unlock()
	if game != nil {
		if game.Mods == nil {
			game.Mods = []string{}
		}
		if game.Players == nil {
			game.Players = []domain.PerfPlayer{}
		}
	}
	point := domain.PerfSample{At: now, Online: len(st.Players), Game: game}
	stat, _ := os.ReadFile("/proc/stat")
	cpus := readCPU(string(stat))
	mem, _ := os.ReadFile("/proc/meminfo")
	var total, avail int64
	for _, line := range strings.Split(string(mem), "\n") {
		f := strings.Fields(line)
		if len(f) < 2 {
			continue
		}
		switch f[0] {
		case "MemTotal:":
			total, _ = strconv.ParseInt(f[1], 10, 64)
		case "MemAvailable:":
			avail, _ = strconv.ParseInt(f[1], 10, 64)
		}
	}
	if total >= avail && avail > 0 {
		point.Total = total / 1024
		point.Used = (total - avail) / 1024
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	if s.states[id] == x {
		h.append(point, cpus)
	}
}

var saveLine = regexp.MustCompile(`(?m)^(\d{2}/\d{2}/\d{4} \d\d:\d\d:\d\d): (PrepareSave: ZDOExtraData\.PrepareSave done|World save \(5/5\) done\. Total time) \[([\d,]+)ms\]`)

func recentSaves(path string) []domain.SavePerf {
	out := []domain.SavePerf{}
	f, err := os.Open(path)
	if err != nil {
		return out
	}
	defer f.Close()
	info, err := f.Stat()
	if err != nil || !info.Mode().IsRegular() {
		return out
	}
	// Bounded tail, no raw log text or player identities in the response.
	const limit = 256 << 10
	data, err := io.ReadAll(io.NewSectionReader(f, max(0, info.Size()-limit), limit))
	if err != nil {
		return out
	}
	var prep *int64
	var started time.Time
	for _, m := range saveLine.FindAllStringSubmatch(string(data), -1) {
		at, err := time.ParseInLocation("01/02/2006 15:04:05", m[1], time.Local)
		if err != nil {
			continue
		}
		ms, err := strconv.ParseInt(strings.ReplaceAll(m[3], ",", ""), 10, 64)
		if err != nil {
			continue
		}
		if strings.HasPrefix(m[2], "PrepareSave") {
			prep = &ms
			started = at
			continue
		}
		if at.Before(started) || at.Sub(started) > 2*time.Minute {
			prep = nil
		}
		out = append(out, domain.SavePerf{At: at.UTC(), Duration: ms, Prepare: prep})
		prep = nil
	}
	return out[max(0, len(out)-12):]
}

func (s *Service) Performance(ctx context.Context, id string) (*domain.Performance, error) {
	if _, err := s.inst.Get(ctx, id); err != nil {
		return nil, err
	}
	out := &domain.Performance{Samples: []domain.PerfSample{}, Saves: recentSaves(s.inst.Paths(id).ConsoleLog())}
	s.mu.Lock()
	if x := s.states[id]; x != nil {
		out.Connected = x.connected && x.status != nil && x.status.Ready
		out.Samples = append(out.Samples, x.metrics.samples...)
	}
	s.mu.Unlock()
	var b domain.BackupPerf
	if data, err := os.ReadFile("/run/infra-vps-valheim-native.json"); err == nil && json.Unmarshal(data, &b) == nil && b.Instance == id && !b.Finished.IsZero() && b.Duration >= 0 {
		out.Backup = &b
	}
	return out, nil
}

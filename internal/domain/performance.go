package domain

import "time"

type PerfPlayer struct {
	Name    string   `json:"name"`
	Send    *float64 `json:"send_bps,omitempty"`
	Receive *float64 `json:"recv_bps,omitempty"`
	Latency *int     `json:"latency_ms,omitempty"`
	Nearby  *int     `json:"nearby,omitempty"`
}

type GamePerf struct {
	Sampled time.Time    `json:"sampled_at"`
	Window  float64      `json:"window_s"`
	Frame   float64      `json:"frame_ms"`
	Peak    float64      `json:"peak_ms"`
	Hitches int          `json:"hitches"`
	Agent   float64      `json:"agent_ms"`
	Events  float64      `json:"events_ms"`
	Map     float64      `json:"map_ms"`
	Objects int          `json:"objects"`
	Mods    []string     `json:"mods"`
	Players []PerfPlayer `json:"players"`
}

type PerfSample struct {
	At     time.Time `json:"at"`
	CPU    *float64  `json:"cpu_pct,omitempty"`
	Steal  *float64  `json:"steal_pct,omitempty"`
	Cores  []float64 `json:"cores,omitempty"`
	Total  int64     `json:"ram_total_mb,omitempty"`
	Used   int64     `json:"ram_used_mb,omitempty"`
	Online int       `json:"online"`
	Game   *GamePerf `json:"game,omitempty"`
}

type BackupPerf struct {
	Instance string    `json:"instance"`
	Finished time.Time `json:"finished_at"`
	Duration int64     `json:"duration_ms"`
	Result   string    `json:"result"`
}
type SavePerf struct {
	At       time.Time `json:"at"`
	Duration int64     `json:"duration_ms"`
	Prepare  *int64    `json:"prepare_ms,omitempty"`
}
type Performance struct {
	Connected bool         `json:"connected"`
	Samples   []PerfSample `json:"samples"`
	Backup    *BackupPerf  `json:"backup,omitempty"`
	Saves     []SavePerf   `json:"saves"`
}

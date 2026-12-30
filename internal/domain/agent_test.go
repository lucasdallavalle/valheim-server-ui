package domain

import "testing"

func f64(v float64) *float64 { return &v }

func TestValidateAgentCommand(t *testing.T) {
	tests := []struct {
		name     string
		req      AgentCommandRequest
		wantErrs int
	}{
		{"save takes no args", AgentCommandRequest{Command: "save"}, 0},
		{"kick needs target", AgentCommandRequest{Command: "kick"}, 1},
		{"kick ok", AgentCommandRequest{Command: "kick", Target: "Bjorn"}, 0},
		{"broadcast needs message", AgentCommandRequest{Command: "broadcast"}, 1},
		{"broadcast bad style", AgentCommandRequest{Command: "broadcast", Message: "hi", Style: "middle"}, 1},
		{"say ok", AgentCommandRequest{Command: "say", Message: "hi"}, 0},
		{"say name too long", AgentCommandRequest{Command: "say", Message: "hi", Name: string(make([]byte, 33))}, 1},
		{"time none set", AgentCommandRequest{Command: "time"}, 1},
		{"time fraction ok", AgentCommandRequest{Command: "time", Fraction: f64(0.5)}, 0},
		{"time fraction out of range", AgentCommandRequest{Command: "time", Fraction: f64(2)}, 1},
		{"time two set", AgentCommandRequest{Command: "time", Skip: "morning", Seconds: f64(60)}, 1},
		{"time bad skip", AgentCommandRequest{Command: "time", Skip: "noon"}, 1},
		{"time seconds ok", AgentCommandRequest{Command: "time", Seconds: f64(3600)}, 0},
		{"setkey ok", AgentCommandRequest{Command: "setkey", Key: "defeated_eikthyr"}, 0},
		{"setkey bad", AgentCommandRequest{Command: "setkey", Key: "bad key!"}, 1},
		{"event ok no anchor", AgentCommandRequest{Command: "event", Event: "army_eikthyr"}, 0},
		{"event needs name", AgentCommandRequest{Command: "event"}, 1},
		{"event half anchor", AgentCommandRequest{Command: "event", Event: "raid", X: f64(1)}, 1},
		{"event full anchor", AgentCommandRequest{Command: "event", Event: "raid", X: f64(1), Z: f64(2)}, 0},
		{"eventstop no args", AgentCommandRequest{Command: "eventstop"}, 0},
		{"Dalinha session", AgentCommandRequest{Command: "dalinha", Target: "0123456789abcdef0123456789abcdef"}, 0},
		{"Dalinha extra field", AgentCommandRequest{Command: "dalinha", Target: "0123456789abcdef0123456789abcdef", Message: "extra"}, 1},
		{"Dalinha uppercase id", AgentCommandRequest{Command: "dalinha", Target: "0123456789ABCDEF0123456789abcdef"}, 1},
		{"Dalinha abort missing id", AgentCommandRequest{Command: "dalinha_abort"}, 1},
		{"Dalinha empty GUID", AgentCommandRequest{Command: "dalinha_abort", Target: "00000000000000000000000000000000"}, 1},
	}
	for _, tc := range tests {
		t.Run(tc.name, func(t *testing.T) {
			got := ValidateAgentCommand(tc.req)
			if len(got) != tc.wantErrs {
				t.Fatalf("got %d field errors %+v, want %d", len(got), got, tc.wantErrs)
			}
		})
	}
}

func TestFishRainParameters(t *testing.T) {
	for _, c := range []struct {
		value string
		ok    bool
	}{
		{"fish:mistlands", true}, {"fish:mountain", true}, {"fish:deepnorth", true}, {"fish:", false}, {"fish:unknown", false}, {"party:swamp", false},
	} {
		req := AgentCommandRequest{Command: "encounter", Target: "0123456789abcdef0123456789abcdef", Message: c.value}
		if (len(ValidateAgentCommand(req)) == 0) != c.ok {
			t.Fatal(c.value)
		}
	}
	if !validEncounterSettings("16383,1,10,1,100,80,90,240,200,120,100,100") || validEncounterSettings("16383,1,5,1,100,60,40,30,200,120,101,50") || !validEncounterSettings("16383,1,5,1,100,60,40,30,200,120") || validEncounterSettings("16383,1,5,1,100,60,40,30,201,120") {
		t.Fatal("automatic limits")
	}
}

func TestCinematicEncounters(t *testing.T) {
	for _, id := range []string{"vaccine", "visions", "medic", "afterlife"} {
		req := AgentCommandRequest{Command: "encounter", Target: "0123456789abcdef0123456789abcdef", Message: id}
		if len(ValidateAgentCommand(req)) != 0 {
			t.Error("rejected", id)
		}
		req.Target = ""
		if len(ValidateAgentCommand(req)) == 0 {
			t.Error("missing target", id)
		}
	}
	if !validEncounterSettings("262143,1,10,1,100,80,90,240,200,120,100,100") ||
		validEncounterSettings("262144,1,10,1,100,80,90,240,200,120,100,100") {
		t.Fatal("invalid 18-bit scene bounds")
	}
}

func TestEncounterCommands(t *testing.T) {
	const token = "0123456789abcdef0123456789abcdef"
	for _, id := range encounterIDs {
		if len(ValidateAgentCommand(AgentCommandRequest{Command: "encounter", Target: token, Message: id})) != 0 {
			t.Fatal(id)
		}
	}
	for _, req := range []AgentCommandRequest{
		{Command: "encounter", Target: token, Message: "save"},
		{Command: "encounter", Message: "fish"},
		{Command: "encounter_config", Target: token, Message: "16383,1,5,1,100,60,40,30"},
		{Command: "encounter_config", Message: "262144,1,5,1,100,60,40,30"},
		{Command: "encounter_config", Message: "16383,1,5,1,100,81,40,30"},
	} {
		if len(ValidateAgentCommand(req)) == 0 {
			t.Fatal(req)
		}
	}
	if len(ValidateAgentCommand(AgentCommandRequest{Command: "encounter_config", Message: "16383,1,5,1,100,60,40,30"})) != 0 {
		t.Fatal("defaults")
	}
}

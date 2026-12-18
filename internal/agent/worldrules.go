package agent

import (
	"context"
	"net/http"
	"net/url"
	"time"

	"github.com/jonasthim/valheim-server-ui/internal/domain"
)

func (s *Service) ApplyWorldRules(ctx context.Context, p domain.InstancePaths, port int, q url.Values) (bool, error) {
	if !Installed(p) {
		return false, nil
	}
	c, err := s.client(p, port)
	if err != nil {
		return false, err
	}
	var result domain.AgentCommandResult
	client := *c
	hc := *c.http
	hc.Timeout = 7 * time.Second
	client.http = &hc
	if err := client.do(ctx, http.MethodPost, "/v1/commands/worldrules", q, "", &result); err != nil {
		var status *statusError
		if asStatusError(err, &status) && status.code == http.StatusNotFound {
			return false, domain.E(domain.CodeConflict, "update the Valheim UI Agent to apply world rules live")
		}
		return false, domain.Wrap(domain.CodeUpstreamError, "could not apply world rules in the running game", err)
	}
	if !result.OK {
		return false, domain.E(domain.CodeConflict, "the game did not confirm the world rules change: "+result.Message)
	}
	return true, nil
}

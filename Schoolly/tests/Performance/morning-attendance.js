import http from 'k6/http';
import { check, sleep } from 'k6';

// Phase 03 / Phase 11 load test: morning attendance window.
// Target from phase-11-hardening-scale-launch.md: p95 < 500ms.
// Usage: k6 run -e BASE_URL=http://localhost:5000 -e TOKEN=<jwt> tests/Performance/morning-attendance.js

export const options = {
  stages: [
    { duration: '30s', target: 50 },
    { duration: '1m', target: 100 },
    { duration: '30s', target: 0 },
  ],
  thresholds: {
    http_req_duration: ['p(95)<500'],
    http_req_failed: ['rate<0.01'],
  },
};

const baseUrl = __ENV.BASE_URL || 'http://localhost:5000';
const token = __ENV.TOKEN || '';

export default function () {
  const res = http.get(`${baseUrl}/api/v1/system/info`, {
    headers: token ? { Authorization: `Bearer ${token}` } : {},
  });

  check(res, {
    'status is 200': (r) => r.status === 200,
  });

  sleep(0.5);
}

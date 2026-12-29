// k6: mô phỏng nhiều client độc giả dùng đồng thời (NFR-02, NFR-03). Chạy qua run-loadtest.sh.
import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE = __ENV.BASE_URL || 'http://127.0.0.1:5080';
const PASSWORD = '12345678'; // mật khẩu demo công khai của dev-seed
const VUS = Number(__ENV.VUS || 50);
const TERMS = ['', 'history', 'science', 'the', 'a', 'Nhà giả kim', 'geography', 'guide', 'world', '978'];

export const options = {
  scenarios: {
    readers: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '15s', target: VUS },
        { duration: '90s', target: VUS },
      ],
      gracefulRampDown: '5s',
    },
  },
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max', 'count'],
  thresholds: {
    'http_req_failed': ['rate<0.01'],
    'http_req_duration{name:search}': ['p(95)<2000'],
    'http_req_duration{name:loan_history}': ['p(95)<2000'],
    'http_req_duration{name:book_detail}': ['p(95)<2000'],
    'http_req_duration{name:login}': ['max>=0'],
    'http_req_duration{name:admin_users}': ['p(95)<2000'],
  },
};

function login(identifier) {
  const res = http.post(`${BASE}/api/auth/login`, JSON.stringify({ identifier, password: PASSWORD }), {
    headers: { 'Content-Type': 'application/json' },
    tags: { name: 'login' },
  });
  check(res, { 'login 200': (r) => r.status === 200 });
  return res.status === 200 ? res.json('accessToken') : null;
}

function get(path, token, name) {
  const res = http.get(`${BASE}${path}`, { headers: { Authorization: `Bearer ${token}` }, tags: { name } });
  check(res, { [`${name} 200`]: (r) => r.status === 200 });
  return res;
}

export function setup() {
  return { admin: login('admin@gmail.com') };
}

let token = null;

export default function (data) {
  if (!token) {
    token = login(`lt${__VU}@libero.local`);
    if (!token) { sleep(1); return; }
  }

  const term = encodeURIComponent(TERMS[Math.floor(Math.random() * TERMS.length)]);
  const page = 1 + Math.floor(Math.random() * 3);
  const search = get(`/api/books/search?query=${term}&page=${page}&pageSize=20`, token, 'search');
  sleep(1);

  const items = search.status === 200 ? search.json('items') : null;
  if (items && items.length) {
    get(`/api/books/${items[Math.floor(Math.random() * items.length)].bookId}`, token, 'book_detail');
    sleep(1);
  }

  get('/api/loans/mine?page=1&pageSize=20', token, 'loan_history');
  if (__VU === 1) {
    get(`/api/admin/users?page=${1 + (__ITER % 30)}&pageSize=20`, data.admin, 'admin_users');
  }
  sleep(1);
}

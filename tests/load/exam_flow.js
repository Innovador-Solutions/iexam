// iExam Phase-2 spike — exam-delivery flow load test (Scenario C: login -> start -> autosave loop -> submit).
//
// Each VU is one candidate (enrollment C<vu>). Drives the real hot path: three-factor login, start (fixes the
// server deadline), repeated batched autosave, then submit. Validates latency and that no acknowledged answer
// is lost (every ACK advances ackedSeq monotonically).
//
// Run (example, scaled to this box):
//   BASE=http://localhost:5100 VUS=300 DURATION=60s QUESTIONS=60 \
//     k6 run tests/load/exam_flow.js
//
// On provisioned infrastructure, raise VUS toward 10000 with the ramping-vus executor (see README).

import http from 'k6/http';
import { check, sleep } from 'k6';
import { Trend, Counter } from 'k6/metrics';

const BASE = __ENV.BASE || 'http://localhost:5100';
const QUESTIONS = parseInt(__ENV.QUESTIONS || '60', 10);
const SAVE_INTERVAL = parseFloat(__ENV.SAVE_INTERVAL || '2'); // seconds between autosave batches

const loginTrend = new Trend('iexam_login', true);
const startTrend = new Trend('iexam_start', true);
const saveTrend = new Trend('iexam_autosave', true);
const submitTrend = new Trend('iexam_submit', true);
const lostAcks = new Counter('iexam_lost_acks');

// One iteration per VU == one candidate attempting exactly once (login -> start -> autosave loop -> submit).
export const options = {
    scenarios: {
        exam: {
            executor: 'per-vu-iterations',
            vus: parseInt(__ENV.VUS || '300', 10),
            iterations: 1,
            maxDuration: __ENV.MAX_DURATION || '120s',
        },
    },
    thresholds: {
        'iexam_autosave': ['p(95)<500'],
        'iexam_login': ['p(95)<1000'],
        'iexam_start': ['p(95)<1000'],
        'http_req_failed': ['rate<0.01'],
        'iexam_lost_acks': ['count==0'],
    },
};

function jsonHeaders(token) {
    const h = { 'Content-Type': 'application/json' };
    if (token) h['Authorization'] = `Bearer ${token}`;
    return h;
}

export default function () {
    const enrollment = `C${__VU}`;

    // 1. Login (three factors).
    const loginRes = http.post(`${BASE}/exam-api/v1/auth/login`,
        JSON.stringify({ enrollmentNo: enrollment, cnic: '0000000000000', password: 'exampass' }),
        { headers: jsonHeaders(), tags: { op: 'login' } });
    loginTrend.add(loginRes.timings.duration);
    if (!check(loginRes, { 'login 200': (r) => r.status === 200 })) return;
    const token = loginRes.json('token');

    // 2. Start (fixes the server-side deadline).
    const startRes = http.post(`${BASE}/exam-api/v1/attempt/start`, null,
        { headers: jsonHeaders(token), tags: { op: 'start' } });
    startTrend.add(startRes.timings.duration);
    if (!check(startRes, { 'start 200': (r) => r.status === 200 })) return;
    const attemptId = startRes.json('id');

    // 3. Autosave loop: answer questions in batches, each advancing a monotonic per-slot sequence.
    let seq = 0;
    let lastAcked = 0;
    const deadline = Date.now() + (parseFloat(__ENV.DURATION_SECONDS || '55') * 1000);
    while (Date.now() < deadline) {
        // Distinct slots per batch (a real client never sends two entries for the same slot in one batch).
        const n = 1 + Math.floor(Math.random() * 5);
        const slots = new Set();
        while (slots.size < n) slots.add(1 + Math.floor(Math.random() * QUESTIONS));
        const batch = [];
        for (const slot of slots) {
            seq++;
            batch.push({
                slotNo: slot,
                selectedMask: 1 << Math.floor(Math.random() * 4), // one canonical option (single-choice)
                markedForReview: Math.random() < 0.1,
                clientSeq: seq,
            });
        }
        const saveRes = http.put(`${BASE}/exam-api/v1/attempt/${attemptId}/answers`,
            JSON.stringify({ entries: batch }), { headers: jsonHeaders(token), tags: { op: 'autosave' } });
        saveTrend.add(saveRes.timings.duration);
        if (check(saveRes, { 'save 200': (r) => r.status === 200 })) {
            const acked = saveRes.json('ackedSeq');
            if (acked < lastAcked) lostAcks.add(1); // ack must never go backwards
            lastAcked = Math.max(lastAcked, acked);
        }
        sleep(SAVE_INTERVAL);
    }

    // 4. Submit (End Exam) — idempotent.
    const submitRes = http.post(`${BASE}/exam-api/v1/attempt/${attemptId}/submit`, null,
        { headers: jsonHeaders(token), tags: { op: 'submit' } });
    submitTrend.add(submitRes.timings.duration);
    check(submitRes, { 'submit 200': (r) => r.status === 200 });
}

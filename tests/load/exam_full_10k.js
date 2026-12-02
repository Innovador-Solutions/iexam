// iExam Phase-10 full-scale load profile — 10,000 concurrent candidates on the exam-delivery hot path.
//
// Same candidate journey as exam_flow.js (three-factor login -> start -> autosave loop -> submit) but driven
// by the ramping-vus executor so the concurrency curve matches a real exam window: a warm-up, a steep ramp as
// candidates arrive, a sustained plateau at peak, then a ramp-down as papers are submitted. The autosave loop
// length follows the exam duration, so at plateau ~10k VUs each hold an open attempt and autosave every few
// seconds — the worst case the server timer, autosave stored procedure and connection pool must absorb.
//
// Run at full scale on provisioned infrastructure (behind the ExamApi load balancer):
//   BASE=https://exam.board.example VUS=10000 QUESTIONS=100 DURATION_SECONDS=1200 \
//     k6 run tests/load/exam_full_10k.js
//
// Run a scaled rehearsal on a single box (proves the script + thresholds; not a capacity result):
//   BASE=http://localhost:5100 VUS=300 DURATION_SECONDS=60 k6 run tests/load/exam_full_10k.js
//
// Credentials: VU i signs in as enrollment C<i> with the seeded load password. Generate the matching cohort
// with the ExamApi dev seed endpoint (POST /exam-api/v1/dev/seed-load) or dlv.usp_SeedLoad before the run.

import http from 'k6/http';
import { check, sleep } from 'k6';
import { Trend, Counter } from 'k6/metrics';

const BASE = __ENV.BASE || 'http://localhost:5100';
const QUESTIONS = parseInt(__ENV.QUESTIONS || '100', 10);
const SAVE_INTERVAL = parseFloat(__ENV.SAVE_INTERVAL || '3'); // seconds between autosave batches
const PEAK = parseInt(__ENV.VUS || '10000', 10);
const DURATION_SECONDS = parseFloat(__ENV.DURATION_SECONDS || '1200'); // per-candidate attempt length

const loginTrend = new Trend('iexam_login', true);
const startTrend = new Trend('iexam_start', true);
const saveTrend = new Trend('iexam_autosave', true);
const submitTrend = new Trend('iexam_submit', true);
const lostAcks = new Counter('iexam_lost_acks');

export const options = {
    // Arrival curve of an exam window: ramp up, hold at peak, drain. Tune stages per the real window length.
    scenarios: {
        exam_window: {
            executor: 'ramping-vus',
            startVUs: 0,
            stages: [
                { duration: __ENV.WARMUP || '2m', target: Math.ceil(PEAK * 0.1) },  // early arrivals
                { duration: __ENV.RAMP || '5m', target: PEAK },                       // steep ramp to peak
                { duration: __ENV.PLATEAU || '15m', target: PEAK },                   // sustained peak load
                { duration: __ENV.DRAIN || '5m', target: 0 },                         // submissions drain
            ],
            gracefulRampDown: '2m',
        },
    },
    // SLOs from docs/08: autosave is the dominant request and must stay fast under peak.
    thresholds: {
        'iexam_autosave': ['p(95)<500', 'p(99)<1000'],
        'iexam_login': ['p(95)<1500'],
        'iexam_start': ['p(95)<1500'],
        'iexam_submit': ['p(95)<2000'],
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
    // Unique, stable candidate identity per VU across the run.
    const enrollment = `C${__VU}`;

    const loginRes = http.post(`${BASE}/exam-api/v1/auth/login`,
        JSON.stringify({ enrollmentNo: enrollment, cnic: '0000000000000', password: 'exampass' }),
        { headers: jsonHeaders(), tags: { op: 'login' } });
    loginTrend.add(loginRes.timings.duration);
    if (!check(loginRes, { 'login 200': (r) => r.status === 200 })) return;
    const token = loginRes.json('token');

    const startRes = http.post(`${BASE}/exam-api/v1/attempt/start`, null,
        { headers: jsonHeaders(token), tags: { op: 'start' } });
    startTrend.add(startRes.timings.duration);
    if (!check(startRes, { 'start 200': (r) => r.status === 200 })) return;
    const attemptId = startRes.json('id');

    let seq = 0;
    let lastAcked = 0;
    const deadline = Date.now() + DURATION_SECONDS * 1000;
    while (Date.now() < deadline) {
        const n = 1 + Math.floor(Math.random() * 5);
        const slots = new Set();
        while (slots.size < n) slots.add(1 + Math.floor(Math.random() * QUESTIONS));
        const batch = [];
        for (const slot of slots) {
            seq++;
            batch.push({
                slotNo: slot,
                selectedMask: 1 << Math.floor(Math.random() * 4),
                markedForReview: Math.random() < 0.1,
                clientSeq: seq,
            });
        }
        const saveRes = http.put(`${BASE}/exam-api/v1/attempt/${attemptId}/answers`,
            JSON.stringify({ entries: batch }), { headers: jsonHeaders(token), tags: { op: 'autosave' } });
        saveTrend.add(saveRes.timings.duration);
        if (check(saveRes, { 'save 200': (r) => r.status === 200 })) {
            const acked = saveRes.json('ackedSeq');
            if (acked < lastAcked) lostAcks.add(1); // ACK must never regress
            lastAcked = Math.max(lastAcked, acked);
        }
        sleep(SAVE_INTERVAL);
    }

    const submitRes = http.post(`${BASE}/exam-api/v1/attempt/${attemptId}/submit`, null,
        { headers: jsonHeaders(token), tags: { op: 'submit' } });
    submitTrend.add(submitRes.timings.duration);
    check(submitRes, { 'submit 200': (r) => r.status === 200 });
}

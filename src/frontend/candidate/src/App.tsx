import { useState } from "react";
import type { StartResponse } from "./api/types";
import { LoginScreen } from "./screens/LoginScreen";
import { RulesScreen } from "./screens/RulesScreen";
import { ExamScreen } from "./screens/ExamScreen";

type Flow =
  | { step: "login" }
  | { step: "rules"; token: string }
  | { step: "exam"; token: string; attempt: StartResponse };

export function App() {
  const [flow, setFlow] = useState<Flow>({ step: "login" });

  return (
    <div className="app">
      <header className="appbar">
        <span className="brand">iExam</span>
        <span className="brand-sub">Board of Examination</span>
      </header>
      <main className="main">
        {flow.step === "login" && <LoginScreen onAuthenticated={(token) => setFlow({ step: "rules", token })} />}
        {flow.step === "rules" && (
          <RulesScreen
            token={flow.token}
            onStart={(attempt) => setFlow({ step: "exam", token: flow.token, attempt })}
          />
        )}
        {flow.step === "exam" && (
          <ExamScreen token={flow.token} attempt={flow.attempt} />
        )}
      </main>
    </div>
  );
}

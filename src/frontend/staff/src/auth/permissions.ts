// Permission string constants (mirror of iExam.Modules.Identity.Authorization.Permissions).
export const P = {
  MonitoringView: "monitoring.view",
  ReportsView: "reports.view",
  ResultsView: "results.view",
  ResultsRelease: "results.release",
  ResultsWithhold: "results.withhold",
  ResultsExport: "results.export",
  AuditView: "audit.view",
  AuditOverrideDetail: "audit.view-override-detail",
  QuestionsView: "questions.view",
  QuestionsCreate: "questions.create",
  QuestionsApprove: "questions.approve",
  SubjectsManage: "subjects.manage",
  PapersCreate: "papers.create",
  PapersSubmit: "papers.submit",
  PapersReview: "papers.review",
} as const;

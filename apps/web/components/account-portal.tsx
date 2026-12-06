"use client";

import { useEffect, useState } from "react";
import { PurchaseHistory } from "@/components/development-purchase";

type Account = {
  userId: string;
  tenantId: string;
  email: string;
  displayName: string;
  tenantRole: string;
  createdAtUtc: string;
};

type SessionResponse = { user: Account; expiresAtUtc: string };

export default function AccountPortal() {
  const [account, setAccount] = useState<Account | null>(null);
  const [mode, setMode] = useState<"login" | "register">("login");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [displayName, setDisplayName] = useState("");
  const [tenantName, setTenantName] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [ready, setReady] = useState(false);

  useEffect(() => {
    let active = true;
    fetch("/api/identity/me", { cache: "no-store" })
      .then(async (response) => response.ok ? await response.json() as Account : null)
      .then((user) => { if (active) setAccount(user); })
      .catch(() => { if (active) setError("Identity service is unavailable."); })
      .finally(() => { if (active) setReady(true); });
    return () => { active = false; };
  }, []);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      const response = await fetch(`/api/identity/${mode === "login" ? "login" : "register"}`, {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify(mode === "login"
          ? { email, password }
          : { email, password, displayName, tenantName }),
        cache: "no-store",
      });
      const result = await response.json() as SessionResponse | { error?: string; title?: string; errors?: Record<string, string[]> };
      if (!response.ok || !("user" in result)) {
        const validation = "errors" in result ? Object.values(result.errors ?? {}).flat()[0] : undefined;
        setError(validation || ("error" in result ? result.error : undefined) || ("title" in result ? result.title : undefined) || "The account request could not be completed.");
        return;
      }
      setAccount(result.user);
      setPassword("");
    } catch {
      setError("Identity service is unavailable. No account session was created.");
    } finally {
      setBusy(false);
    }
  };

  const logout = async () => {
    setError("");
    const response = await fetch("/api/identity/logout", { method: "POST", cache: "no-store" });
    if (response.ok) {
      setAccount(null);
      setMode("login");
    } else setError("Sign out could not be completed.");
  };

  return <main className="account-page">
    <header className="site-header"><a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a><nav aria-label="Main navigation"><a href="/">Catalogue</a><a href="/console">Engineering console</a><a href="/console/marketplace/products">Product management</a></nav></header>
    <section className="account-card" aria-labelledby="account-title">
      <span className="eyebrow">SECURE PLATFORM ACCOUNT</span>
      <h1 id="account-title">{account ? "Your account" : mode === "login" ? "Welcome back" : "Create your workspace"}</h1>
      <p className="account-lede">{account ? "Your session is protected by a short-lived, HTTP-only cookie." : "Create an account to establish a private workspace, or sign in to continue."}</p>
      {!ready ? <p role="status">Checking your account session…</p> : account ? <div className="account-profile">
        <div><span>NAME</span><strong>{account.displayName}</strong></div>
        <div><span>EMAIL</span><strong>{account.email}</strong></div>
        <div><span>WORKSPACE ROLE</span><strong>{account.tenantRole}</strong></div>
        <div><span>WORKSPACE ID</span><code>{account.tenantId}</code></div>
        <button type="button" className="account-submit" onClick={logout}>Sign out</button>
      </div> : <>
        <div className="account-mode" role="group" aria-label="Account action">
          <button type="button" aria-pressed={mode === "login"} onClick={() => { setMode("login"); setError(""); }}>Sign in</button>
          <button type="button" aria-pressed={mode === "register"} onClick={() => { setMode("register"); setError(""); }}>Create account</button>
        </div>
        <form className="account-form" onSubmit={submit}>
          <label>Email<input type="email" autoComplete="email" required maxLength={254} value={email} onChange={(event) => setEmail(event.target.value)} /></label>
          {mode === "register" && <>
            <label>Your name<input autoComplete="name" required maxLength={120} value={displayName} onChange={(event) => setDisplayName(event.target.value)} /></label>
            <label>Workspace name<input autoComplete="organization" required maxLength={120} value={tenantName} onChange={(event) => setTenantName(event.target.value)} /></label>
          </>}
          <label>Password<input type="password" autoComplete={mode === "login" ? "current-password" : "new-password"} required minLength={mode === "register" ? 12 : 1} maxLength={256} value={password} onChange={(event) => setPassword(event.target.value)} />{mode === "register" && <small>12 or more characters with uppercase, lowercase, number and symbol.</small>}</label>
          <button className="account-submit" type="submit" disabled={busy}>{busy ? "Please wait…" : mode === "login" ? "Sign in securely" : "Create account"}</button>
        </form>
      </>}
      {ready && account && <PurchaseHistory />}
      {error && <p className="account-error" role="alert">{error}</p>}
      <p className="account-security">Passwords are hashed by the API. Session tokens are held only in an HTTP-only, same-site cookie, never browser local storage.</p>
    </section>
  </main>;
}

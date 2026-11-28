import type { Metadata } from "next";

export const metadata: Metadata = {
  title: "About | Engineering Products Platform",
  description: "Our journey, impact and vision for a unified, intelligent engineering ecosystem."
};

const ecosystem = [
  { number: "01", title: "Engineering Products", detail: "Discoverable, versioned engineering solutions." },
  { number: "02", title: "Digital Solutions", detail: "Practical digital tools for engineering work." },
  { number: "03", title: "Technical Resources", detail: "Knowledge and resources for product creators." },
  { number: "04", title: "Intelligent Automation", detail: "A direction for simpler, more connected workflows." },
  { number: "05", title: "AI-driven Innovation", detail: "An ambition guiding what we build next." },
  { number: "06", title: "Engineering Services", detail: "Services that help turn ideas into outcomes." }
];

const workflow = [
  { number: "01", title: "Discover", detail: "Collect public engineering issue leads and keep their source links with the opportunity." },
  { number: "02", title: "Validate", detail: "Review evidence and confidence. Issue volume is not treated as proof of demand." },
  { number: "03", title: "Reuse", detail: "Compare existing approaches before deciding whether a new product is justified." },
  { number: "04", title: "Build", detail: "An operator can prepare a draft from the reviewed issue-triage template." },
  { number: "05", title: "Test", detail: "The fixed template's unit tests run before a draft can be prepared." },
  { number: "06", title: "Package", detail: "The archive, manifest and digest are checked, then stored as a private draft." },
  { number: "07", title: "Review", detail: "Drafts can enter a private approval queue. Approval decisions and publishing are not available yet." }
];

export default function AboutPage() {
  return (
    <main className="about-shell">
      <header className="about-header">
        <a className="about-brand" href="/" aria-label="Engineering Products Platform home">
          <span className="brand-mark">EP</span>
          <span>Engineering Products<span className="brand-muted"> Platform</span></span>
        </a>
        <nav aria-label="About navigation">
          <a href="/catalogue">Catalogue</a>
          <a href="/products">Products</a>
          <a className="about-nav-cta" href="/catalogue">Explore products <span aria-hidden="true">↗</span></a>
        </nav>
      </header>

      <section className="about-hero">
        <div className="about-hero-copy about-reveal">
          <span className="about-eyebrow"><i aria-hidden="true" /> OUR STORY / ENGINEERING, CONNECTED</span>
          <h1>Engineering<br />the future.<br /><em>Intelligently.</em></h1>
          <p>Building a unified engineering ecosystem where intelligent automation, AI-driven innovation and accessible engineering products come together.</p>
          <a className="about-primary" href="/catalogue">Explore Engineering Products <span aria-hidden="true">↗</span></a>
          <span className="about-hero-caption"><span className="about-live-dot" /> AN ECOSYSTEM IN THE MAKING</span>
        </div>
        <div className="about-visual about-reveal" aria-label="Abstract visualization of connected engineering disciplines">
          <div className="about-visual-grid" />
          <svg className="about-network" viewBox="0 0 600 600" role="img" aria-labelledby="network-title">
            <title id="network-title">A network of connected engineering ideas</title>
            <defs>
              <radialGradient id="about-core" cx="50%" cy="50%" r="50%"><stop offset="0" stopColor="#b7f7ff" stopOpacity=".95"/><stop offset=".32" stopColor="#45c8ff" stopOpacity=".72"/><stop offset="1" stopColor="#5274ff" stopOpacity="0"/></radialGradient>
              <linearGradient id="about-link" x1="0" x2="1" y1="1" y2="0"><stop stopColor="#59e2ea" stopOpacity=".12"/><stop offset=".5" stopColor="#75dfff" stopOpacity=".8"/><stop offset="1" stopColor="#9a8cff" stopOpacity=".2"/></linearGradient>
            </defs>
            <g className="about-links" fill="none" stroke="url(#about-link)" strokeWidth="1.2">
              <path d="M300 300 130 166 228 87 385 118 477 232 444 402 319 505 154 420 130 166"/>
              <path d="M300 300 385 118M300 300 477 232M300 300 444 402M300 300 319 505M300 300 154 420M300 300 228 87"/>
              <path d="m130 166 347 66M228 87l216 315M385 118 154 420M477 232 319 505" strokeOpacity=".35"/>
            </g>
            <g fill="#101b34" stroke="#83e7fb" strokeWidth="2">
              <circle cx="130" cy="166" r="7"/><circle cx="228" cy="87" r="5"/><circle cx="385" cy="118" r="7"/>
              <circle cx="477" cy="232" r="5"/><circle cx="444" cy="402" r="7"/><circle cx="319" cy="505" r="5"/><circle cx="154" cy="420" r="7"/>
            </g>
            <circle className="about-core-halo" cx="300" cy="300" r="105" fill="url(#about-core)"/>
            <circle cx="300" cy="300" r="49" fill="#0c1428" stroke="#84efff" strokeOpacity=".7"/>
            <circle cx="300" cy="300" r="39" fill="#151e3a" stroke="#a4b6ff" strokeOpacity=".45"/>
            <text x="300" y="305" textAnchor="middle" fill="#e8fbff" fontFamily="Manrope,sans-serif" fontSize="19" fontWeight="800" letterSpacing="-1">EP</text>
          </svg>
          <span className="about-orbit-label orbit-label-a">DISCOVER</span><span className="about-orbit-label orbit-label-b">CREATE</span><span className="about-orbit-label orbit-label-c">DELIVER</span>
          <span className="about-visual-index">FIG 01 <i /> CONNECTED BY DESIGN</span>
        </div>
        <a className="about-scroll" href="#journey"><span /> SCROLL TO EXPLORE</a>
      </section>

      <section className="about-story" id="journey">
        <div className="about-section-kicker"><span>01</span><span>THE JOURNEY</span></div>
        <div className="about-story-grid">
          <div><span className="about-eyebrow">A VISION TAKING SHAPE</span><h2>From a starting point<br />to a connected future.</h2></div>
          <div className="about-story-copy">
            <p>Working towards transforming engineering product discovery and delivery since May 2023, Engineering Products Platform was built with a vision to make engineering solutions more accessible, intelligent, reliable, and scalable.</p>
            <p>We aim to bring engineering products, digital solutions, technical resources, and services together through one unified platform.</p>
            <div className="about-timeline"><span className="timeline-node"/><span className="timeline-line"/><div><small>THE JOURNEY BEGINS</small><strong>May 2023</strong></div><span className="timeline-destination">A MORE CONNECTED<br/>ENGINEERING FUTURE <i>→</i></span></div>
          </div>
        </div>
      </section>

      <section className="about-impact" aria-labelledby="about-impact-title">
        <div className="about-impact-heading"><span className="about-eyebrow">REAL-WORLD REACH</span><h2 id="about-impact-title">Built to create value.</h2><p>A growing ecosystem, shaped by a commitment to useful engineering technology.</p></div>
        <div className="about-stat-grid">
          <article className="about-stat"><span className="about-stat-index">IMPACT / 001</span><strong>1M<span>+</span></strong><h3>Downloads</h3><div className="about-stat-line"/><span className="about-stat-foot">PLATFORM DOWNLOADS</span></article>
          <article className="about-stat"><span className="about-stat-index">IMPACT / 002</span><strong>100<span>+</span></strong><h3>Services Delivered</h3><div className="about-stat-line"/><span className="about-stat-foot">ENGINEERING SERVICES</span></article>
        </div>
      </section>

      <section className="about-ecosystem">
        <div className="about-section-kicker"><span>02</span><span>THE ECOSYSTEM</span></div>
        <div className="about-ecosystem-intro"><div><span className="about-eyebrow">ONE PLATFORM / MANY POSSIBILITIES</span><h2>Connected by<br /><em>what comes next.</em></h2></div><p>Powered by a vision of intelligent automation and AI-driven innovation, we are building an ecosystem that simplifies product discovery, streamlines engineering workflows, supports product creators, and makes advanced engineering solutions easier to access.</p></div>
        <div className="about-ecosystem-grid">{ecosystem.map(item => <article key={item.number}><span>{item.number} <i aria-hidden="true">↗</i></span><h3>{item.title}</h3><p>{item.detail}</p></article>)}</div>
        <p className="about-vision-note"><span>VISION IN PROGRESS</span> This ecosystem describes the direction we are building towards; availability varies by capability.</p>
      </section>

      <section className="about-workflow" aria-labelledby="about-workflow-title">
        <div className="about-section-kicker"><span>03</span><span>FROM PROBLEM TO PRODUCT</span></div>
        <div className="about-workflow-heading">
          <div><span className="about-eyebrow">A HUMAN-REVIEWED PROCESS</span><h2 id="about-workflow-title">Evidence first.<br/><em>Products with purpose.</em></h2></div>
          <p>The Product Factory currently supports public issue research, persisted evidence, rule-based validation, operator scoring and a fixed-template private draft. It does not use an AI provider, run recurring research, or publish products.</p>
        </div>
        <ol className="about-workflow-grid">{workflow.map(step => <li key={step.number}><span>{step.number}</span><h3>{step.title}</h3><p>{step.detail}</p></li>)}</ol>
        <div className="about-trust-note"><span>QUALITY STATUS</span><p>Published releases are versioned and show their artifact digest. Local Development has a no-money simulated checkout and entitlement-checked downloads. Production payments, production downloads, independent security scanning and approval decisions remain unavailable.</p><a href="/catalogue">Browse published releases <span aria-hidden="true">↗</span></a></div>
      </section>

      <section className="about-mission">
        <div className="about-mission-glow" aria-hidden="true"/>
        <div className="about-section-kicker"><span>04</span><span>OUR NORTH STAR</span></div>
        <div className="about-mission-grid">
          <article><span className="about-eyebrow">MISSION / THE WORK</span><h2>Make engineering solutions more accessible, reliable and scalable through a unified digital ecosystem.</h2></article>
          <article className="about-vision"><span className="about-eyebrow">VISION / THE DIRECTION</span><h2>Make engineering products <em>smarter to discover,</em> easier to access, and more powerful to deliver.</h2></article>
        </div>
      </section>

      <section className="about-cta">
        <div className="about-cta-orbit" aria-hidden="true"><span/><span/><span/></div>
        <span className="about-eyebrow">THE NEXT CHAPTER IS OPEN</span>
        <h2>The future of engineering<br /><em>starts here.</em></h2>
        <a className="about-primary" href="/catalogue">Explore Engineering Products <span aria-hidden="true">↗</span></a>
      </section>

      <footer className="about-footer"><a className="about-brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a><span>ENGINEERING, CONNECTED.</span><a href="/catalogue">EXPLORE CATALOGUE ↗</a></footer>
    </main>
  );
}

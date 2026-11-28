type ProductAboutProps = {
  content?: string | null;
  id?: string;
};

export function getProductAboutContent(content?: string | null) {
  const about = content?.trim();
  return about || null;
}

export function ProductAbout({ content, id = "about" }: ProductAboutProps) {
  const about = getProductAboutContent(content);
  if (!about) return null;

  return (
    <section className="detail-note product-about" id={id} aria-labelledby={`${id}-title`}>
      <h2 id={`${id}-title`}>About</h2>
      <p>{about}</p>
    </section>
  );
}

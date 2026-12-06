export default function AdminPage({ title, description }) {
  return (
    <section>
      <div style={{ marginBottom: "28px" }}>
        <h1 style={{ margin: 0, color: "#111827", fontSize: "26px" }}>
          {title}
        </h1>

        <p style={{ color: "#6b7280", marginTop: "8px" }}>
          {description}
        </p>
      </div>

      <div
        style={{
          padding: "28px",
          background: "#ffffff",
          border: "1px solid #e5e7eb",
          borderRadius: "12px",
          color: "#6b7280",
        }}
      >
        This section is ready for implementation.
      </div>
    </section>
  );
}
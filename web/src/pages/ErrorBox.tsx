export function ErrorBox({ error }: { error: Error }) {
  return (
    <div role="alert" className="error-box">
      {error.message}
    </div>
  )
}

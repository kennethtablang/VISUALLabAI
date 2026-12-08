import { Link } from 'react-router'

export default function NotFoundPage({ title = 'Not found', message = 'That page doesn’t exist.' }) {
  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1 className="large-title">{title}</h1>
          <p className="page-subtitle">{message}</p>
        </div>
      </header>
      <div className="page-body"><Link to="/">Go to the visualizer</Link></div>
    </div>
  )
}

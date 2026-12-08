import { Link, Outlet } from 'react-router'
import { LogoIcon } from '../../components/Icons.jsx'

/** Sign-in / registration frame: a single solid card centered on the wallpaper. */
export default function AuthLayout() {
  return (
    <div className="wallpaper auth-wallpaper">
      <main className="auth-card">
        <Link to="/" className="brand auth-brand"><LogoIcon /><span>VisuaLab</span></Link>
        <Outlet />
      </main>
    </div>
  )
}

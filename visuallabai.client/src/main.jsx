import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createBrowserRouter, Navigate, RouterProvider } from 'react-router'
import '@fontsource-variable/inter'
import '@fontsource-variable/jetbrains-mono'
import './styles/tokens.css'
import './styles/app.css'
import { ROLES } from './auth/AuthContext.js'
import AuthProvider from './auth/AuthProvider.jsx'
import RequireAuth from './auth/RequireAuth.jsx'
import AppShell from './components/AppShell.jsx'
import ClassesPage from './pages/ClassesPage.jsx'
import HomeRedirect from './pages/HomeRedirect.jsx'
import NotFoundPage from './pages/NotFoundPage.jsx'
import SubjectPage from './pages/SubjectPage.jsx'
import TopicPage from './pages/TopicPage.jsx'
import AuthLayout from './pages/auth/AuthLayout.jsx'
import LoginPage from './pages/auth/LoginPage.jsx'
import RegisterPage from './pages/auth/RegisterPage.jsx'
import SettingsLayout from './pages/settings/SettingsLayout.jsx'
import UsersPage from './pages/settings/UsersPage.jsx'
import AiProvidersPage from './pages/settings/AiProvidersPage.jsx'

const router = createBrowserRouter([
  {
    element: <AuthLayout />,
    children: [
      { path: 'login', element: <LoginPage /> },
      { path: 'register', element: <RegisterPage /> },
    ],
  },
  {
    path: 'settings',
    element: <RequireAuth roles={[ROLES.Administrator]}><SettingsLayout /></RequireAuth>,
    children: [
      { index: true, element: <Navigate to="users" replace /> },
      { path: 'users', element: <UsersPage /> },
      { path: 'ai', element: <AiProvidersPage /> },
    ],
  },
  {
    element: <AppShell />,
    children: [
      { index: true, element: <HomeRedirect /> },
      { path: 'classes', element: <RequireAuth><ClassesPage /></RequireAuth> },
      { path: 'learn/:subjectSlug', element: <SubjectPage /> },
      { path: 'learn/:subjectSlug/:topicSlug', element: <TopicPage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <AuthProvider>
      <RouterProvider router={router} />
    </AuthProvider>
  </StrictMode>,
)

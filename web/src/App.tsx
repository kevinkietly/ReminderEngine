import { NavLink, Navigate, Route, Routes } from 'react-router'
import { ItemsPage } from './pages/ItemsPage'
import { NewItemPage } from './pages/NewItemPage'
import { NewRulePage } from './pages/NewRulePage'
import { RulesPage } from './pages/RulesPage'
import { SendsPage } from './pages/SendsPage'

export function App() {
  return (
    <>
      <nav className="top-nav">
        <span className="brand">Reminder Engine</span>
        <NavLink to="/rules">Rules</NavLink>
        <NavLink to="/items">Items</NavLink>
        <NavLink to="/sends">Sent messages</NavLink>
      </nav>
      <main>
        <Routes>
          <Route path="/" element={<Navigate to="/rules" replace />} />
          <Route path="/rules" element={<RulesPage />} />
          <Route path="/rules/new" element={<NewRulePage />} />
          <Route path="/items" element={<ItemsPage />} />
          <Route path="/items/new" element={<NewItemPage />} />
          <Route path="/sends" element={<SendsPage />} />
          <Route path="*" element={<p>Page not found.</p>} />
        </Routes>
      </main>
    </>
  )
}

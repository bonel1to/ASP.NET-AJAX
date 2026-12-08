import { Link, NavLink, Route, Routes } from 'react-router-dom';
import TaskPage from './TaskPage.jsx';

export default function App() {
  return (
    <>
      <header className="site-header">
        <nav className="container navigation" aria-label="Главная навигация">
          <NavLink to="/" end>Задачи</NavLink>
          <NavLink to="/about">О приложении</NavLink>
        </nav>
      </header>

      <main className="container content">
        <Routes>
          <Route path="/" element={<TaskPage />}>
            <Route path="about" element={<AboutPage />} />
          </Route>
        </Routes>
      </main>
    </>
  );
}

function AboutPage() {
  return (
    <section className="panel">
      <h1>О приложении</h1>
      <p>Мои задачи - планировщик (или просто туду). Добавляйте дела, отмечайте выполненные и удаляйте задачи, которые больше не нужны.</p>
      <Link to="/">Вернуться к задачам</Link>
    </section>
  );
}

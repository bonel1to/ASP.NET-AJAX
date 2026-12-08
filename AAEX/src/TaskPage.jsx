import { useRef, useState } from 'react';
import { useOutlet } from 'react-router-dom';
import TaskForm from './components/TaskForm.jsx';
import TaskList from './components/TaskList.jsx';

const initialTasks = [
  { id: 1, text: 'Повторить компоненты React', completed: false },
  { id: 2, text: 'Купить продукты', completed: false },
  { id: 3, text: 'Разобрать конспект', completed: true },
];

export default function TaskPage() {
  const [tasks, setTasks] = useState(initialTasks);
  const nextId = useRef(initialTasks.length + 1);
  const aboutPage = useOutlet();

  function addTask(text) {
    const task = { id: nextId.current++, text, completed: false };
    setTasks((currentTasks) => [...currentTasks, task]);
  }

  function toggleTask(id) {
    setTasks((currentTasks) => currentTasks.map((task) => (
      task.id === id ? { ...task, completed: !task.completed } : task
    )));
  }

  function deleteTask(id) {
    setTasks((currentTasks) => currentTasks.filter((task) => task.id !== id));
  }

  if (aboutPage) return aboutPage;

  const completedCount = tasks.filter((task) => task.completed).length;

  return (
    <section aria-labelledby="page-title">
      <h1 id="page-title">Мои задачи</h1>
      <TaskForm onAdd={addTask} />
      <p className="task-count" role="status">Всего: {tasks.length}, выполнено: {completedCount}</p>
      <TaskList tasks={tasks} onToggle={toggleTask} onDelete={deleteTask} />
    </section>
  );
}

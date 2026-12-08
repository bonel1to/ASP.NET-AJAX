export default function TaskItem({ task, onToggle, onDelete }) {
  return (
    <li className={task.completed ? 'panel task-item completed' : 'panel task-item'}>
      <span className="task-text">{task.text}</span>
      <div className="task-actions">
        <button
          type="button"
          className="complete-button"
          aria-pressed={task.completed}
          onClick={() => onToggle(task.id)}
        >
          Выполнено
        </button>
        <button type="button" className="delete-button" onClick={() => onDelete(task.id)}>
          Удалить
        </button>
      </div>
    </li>
  );
}

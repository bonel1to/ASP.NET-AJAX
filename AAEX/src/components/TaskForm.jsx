import { useState } from 'react';

export default function TaskForm({ onAdd }) {
  const [text, setText] = useState('');
  const [showError, setShowError] = useState(false);

  function handleSubmit(event) {
    event.preventDefault();

    const taskText = text.trim();
    if (!taskText) {
      setShowError(true);
      return;
    }

    onAdd(taskText);
    setText('');
    setShowError(false);
  }

  return (
    <form className="panel task-form" onSubmit={handleSubmit}>
      <label htmlFor="task-text">Новая задача</label>
      <div className="form-row">
        <input
          id="task-text"
          type="text"
          value={text}
          onChange={(event) => {
            setText(event.target.value);
            if (showError && event.target.value.trim()) setShowError(false);
          }}
          aria-invalid={showError}
          aria-describedby={showError ? 'task-error' : undefined}
        />
        <button className="add-button" type="submit">Добавить</button>
      </div>
      {showError && <p className="form-error" id="task-error" role="alert">Введите текст задачи.</p>}
    </form>
  );
}

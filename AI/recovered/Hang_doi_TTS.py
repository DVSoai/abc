from pathlib import Path


class ProcessingQueue:
    """Hai phương thức khôi phục từ lớp ProcessingQueue của bản phát hành."""

    def pending(self):
        return [task for task in self.tasks if task.status != "completed"]

    def reserve_output(self, path):
        path = Path(path)
        reserved = {str(Path(task.output).absolute()).casefold() for task in self.pending() if task.output}
        candidate, number = path, 2
        while candidate.exists() or str(candidate.absolute()).casefold() in reserved:
            candidate = path.with_name(f"{path.stem} ({number}){path.suffix}")
            number += 1
        return candidate


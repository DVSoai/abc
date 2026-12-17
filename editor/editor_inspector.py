from PySide6.QtCore import Qt, Signal
from PySide6.QtGui import QDoubleValidator
from PySide6.QtWidgets import QHBoxLayout, QLabel, QLineEdit, QSlider, QVBoxLayout, QWidget


class InspectorValue(QWidget):
    committed = Signal(float)

    def __init__(self, label, low, high, step, parent=None):
        super().__init__(parent)
        self.low, self.high, self.step = low, high, step
        self.decimals = 0 if step >= 1 else 2
        layout = QVBoxLayout(self)
        layout.setContentsMargins(0, 0, 0, 0)
        layout.setSpacing(2)
        title = QLabel(label)
        title.setWordWrap(True)
        layout.addWidget(title)
        row = QHBoxLayout()
        row.setSpacing(7)
        self.slider = QSlider(Qt.Orientation.Horizontal)
        self.slider.setAccessibleName(label)
        self.slider.setRange(0, round((high - low) / step))
        self.number = QLineEdit()
        self.number.setObjectName("inspectorNumber")
        self.number.setAccessibleName(label + " · giá trị")
        self.number.setAlignment(Qt.AlignmentFlag.AlignRight)
        validator = QDoubleValidator(low, high, self.decimals, self.number)
        validator.setNotation(QDoubleValidator.Notation.StandardNotation)
        self.number.setValidator(validator)
        self.number.setFixedSize(67, 27)
        self.slider.valueChanged.connect(self.slider_changed)
        self.slider.sliderReleased.connect(self.commit)
        self.number.editingFinished.connect(self.commit)
        row.addWidget(self.slider, 1)
        row.addWidget(self.number)
        layout.addLayout(row)
        self.set_value(low)

    def slider_changed(self, position):
        self.show_number(self.low + position * self.step)
        if not self.slider.isSliderDown():
            self.commit()

    def set_value(self, value):
        self.slider.blockSignals(True)
        self.slider.setValue(round((value - self.low) / self.step))
        self.slider.blockSignals(False)
        self.current = min(self.high, max(self.low, round(value, self.decimals)))
        self.show_number(self.current)

    def show_number(self, value):
        self.number.setText(self.number.validator().locale().toString(float(value), "f", self.decimals))

    def commit(self):
        value, valid = self.number.validator().locale().toDouble(self.number.text())
        if valid and self.low <= value <= self.high and abs(value - self.current) >= .00001:
            self.set_value(value)
            self.committed.emit(value)

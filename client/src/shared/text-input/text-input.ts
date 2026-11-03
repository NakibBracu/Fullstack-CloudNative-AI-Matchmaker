import { Component, input, Self } from '@angular/core';
import { ControlValueAccessor, Form, FormControl, NgControl, ReactiveFormsModule } from '@angular/forms';

@Component({
  selector: 'app-text-input',
  imports: [ReactiveFormsModule],
  templateUrl: './text-input.html',
  styleUrl: './text-input.css'
})
export class TextInput implements ControlValueAccessor {

  label = input<string>('');
  type = input<string>('text');
  maxDate = input<string>('');

  // @Self() to not going up the component tree looking for NgControl
  // It's like a dependency Injection Modifier 
  // It only works with the current element
  // and not to search in the parent elements
  constructor(@Self() public ngControl:NgControl) {
    ngControl.valueAccessor = this;
   }

  writeValue(obj: any): void {

  }

  registerOnChange(fn: any): void {

  }

  registerOnTouched(fn: any): void {
  }

  get control(): FormControl{
    return this.ngControl.control as FormControl;
  }


}

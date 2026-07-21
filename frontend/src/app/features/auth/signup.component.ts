import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UiComponent } from '../../shared/ui/ui.component';

@Component({
  selector: 'app-signup',
  standalone: true,
  imports: [RouterLink, UiComponent],
  templateUrl: './signup.component.html',
  styleUrls: ['./signup.component.css']
})
export class SignupComponent {}

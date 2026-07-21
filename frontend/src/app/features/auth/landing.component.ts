import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { UiComponent } from '../../shared/ui/ui.component';

@Component({
  selector: 'app-landing',
  standalone: true,
  imports: [RouterLink, UiComponent],
  templateUrl: './landing.component.html',
  styleUrls: ['./landing.component.css']
})
export class LandingComponent {}

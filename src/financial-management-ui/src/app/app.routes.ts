import { Routes } from '@angular/router';
import { DashboardComponent } from './features/dashboard/dashboard.component';
import { UploadComponent } from './features/upload/upload.component';
import { ValidationComponent } from './features/validation/validation.component';

export const routes: Routes = [
    { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
    { path: 'dashboard', component: DashboardComponent },
    { path: 'upload', component: UploadComponent },
    { path: 'validation/:id', component: ValidationComponent },
    { path: '**', redirectTo: 'dashboard' }
];

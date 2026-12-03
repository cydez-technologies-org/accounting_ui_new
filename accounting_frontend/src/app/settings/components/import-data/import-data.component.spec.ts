import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ReactiveFormsModule } from '@angular/forms';
import { ImportDataComponent } from './import-data.component';
import { MasterService } from '../../../master/services/master.service';
import { ImportDataWorkflowService } from './import-data-workflow.service';
import { RouterTestingModule } from '@angular/router/testing';
import { of } from 'rxjs';

describe('ImportDataComponent', () => {
  let component: ImportDataComponent;
  let fixture: ComponentFixture<ImportDataComponent>;
  let masterService: jasmine.SpyObj<MasterService>;
  let workflow: jasmine.SpyObj<ImportDataWorkflowService>;

  beforeEach(async () => {
    masterService = jasmine.createSpyObj('MasterService', ['getBranches', 'getItemImportHistory']);
    masterService.getBranches.and.returnValue(of({ branches: [] }));
    masterService.getItemImportHistory.and.returnValue(of([]));

    workflow = jasmine.createSpyObj('ImportDataWorkflowService', ['startParsing', 'progress$', 'clear', 'getParsedState']);
    (workflow as any).progress$ = of({ mode: 'idle', percent: 0 });
    workflow.startParsing.and.returnValue(of());

    await TestBed.configureTestingModule({
      imports: [ImportDataComponent, ReactiveFormsModule, RouterTestingModule],
      providers: [
        { provide: MasterService, useValue: masterService },
        { provide: ImportDataWorkflowService, useValue: workflow }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(ImportDataComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should initialize with empty form', () => {
    expect(component.importForm.get('dataType')?.value).toBe('');
    expect(component.importForm.get('file')?.value).toBe('');
  });
});

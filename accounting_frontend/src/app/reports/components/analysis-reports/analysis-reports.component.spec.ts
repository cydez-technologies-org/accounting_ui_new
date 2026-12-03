import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AnalysisReportsComponent } from './analysis-reports.component';

describe('AnalysisReportsComponent', () => {
  let component: AnalysisReportsComponent;
  let fixture: ComponentFixture<AnalysisReportsComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      declarations: [AnalysisReportsComponent]
    })
    .compileComponents();

    fixture = TestBed.createComponent(AnalysisReportsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});

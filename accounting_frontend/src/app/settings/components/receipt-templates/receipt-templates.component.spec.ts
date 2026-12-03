import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ReceiptTemplatesComponent } from './receipt-templates.component';

describe('ReceiptTemplatesComponent', () => {
  let component: ReceiptTemplatesComponent;
  let fixture: ComponentFixture<ReceiptTemplatesComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      declarations: [ReceiptTemplatesComponent]
    })
    .compileComponents();

    fixture = TestBed.createComponent(ReceiptTemplatesComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});

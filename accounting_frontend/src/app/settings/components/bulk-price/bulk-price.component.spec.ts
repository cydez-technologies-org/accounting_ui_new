import { ComponentFixture, TestBed } from '@angular/core/testing';

import { BulkPriceComponent } from './bulk-price.component';

describe('BulkPriceComponent', () => {
  let component: BulkPriceComponent;
  let fixture: ComponentFixture<BulkPriceComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      declarations: [BulkPriceComponent]
    })
    .compileComponents();

    fixture = TestBed.createComponent(BulkPriceComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
